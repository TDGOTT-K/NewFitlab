"""Pinned direct-variation metadata and real Host/MCP schema parity; no captured answers or file writes."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parents[1]
VERSION = "type-variations-v1"
METHOD = "catalog.variations"
LANGUAGES = ("en", "zh", "ja", "de", "ru", "fr")
SAMPLES = (438, 439, 2048, 2046, 587, 11371, 9942, 0, 34)


def load(path):
    return json.loads((ROOT / path).read_text("utf-8"))


def source_catalog(path, lock):
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
    assert digest.hexdigest() == lock["sha256"]
    with zipfile.ZipFile(path) as archive:
        def rows(table):
            result = {}
            for line in archive.open(table + ".jsonl"):
                row = json.loads(line)
                assert row["_key"] not in result
                result[row["_key"]] = row
            return result

        types, groups, categories, meta = (rows(t) for t in ("types", "groups", "categories", "metaGroups"))
    children = {}
    for type_id, row in sorted(types.items()):
        if "variationParentTypeID" in row:
            parent = row["variationParentTypeID"]
            assert parent >= 0 and parent in types
            children.setdefault(parent, []).append(type_id)
        if "metaGroupID" in row:
            assert row["metaGroupID"] >= 0 and row["metaGroupID"] in meta
    assert sum(map(len, children.values())) == 4796
    assert len(children[439]) == 18 and types[438]["variationParentTypeID"] == 439
    assert "metaGroupID" not in types[34] and "variationParentTypeID" not in types[0]

    def names(row):
        raw = row.get("name", {})
        return {language: raw[language] for language in LANGUAGES if language in raw}

    def project(type_id):
        row = types[type_id]
        group = groups[row["groupID"]]
        category = categories[group["categoryID"]]
        meta_id = row.get("metaGroupID")
        summary = {"typeId": type_id, "name": row["name"]["en"], "groupId": row["groupID"],
                   "categoryId": group["categoryID"], "published": row.get("published", False),
                   "names": names(row), "groupNames": names(group), "categoryNames": names(category)}
        return {"type": summary, "variationParentTypeId": row.get("variationParentTypeID"),
                "metaGroup": None if meta_id is None else {"metaGroupId": meta_id, "names": names(meta[meta_id])}}

    def response(type_id, published_only):
        selected = project(type_id)
        parent_id = selected["variationParentTypeId"]
        return {"selected": selected, "parent": None if parent_id is None else project(parent_id),
                "children": [project(child) for child in children.get(type_id, [])
                             if not published_only or types[child].get("published", False)]}

    return response


def verify_transports(dotnet, lock, expected):
    from jsonschema import Draft202012Validator

    schema = load("src/NEngine.Host/Fitting/type-variations-v1.schema.json")
    Draft202012Validator.check_schema(schema)
    validators = {key: Draft202012Validator({"$ref": f"#/$defs/{key}", "$defs": schema["$defs"]})
                  for key in ("request", "response")}
    for mode in ("serve", "mcp"):
        process = subprocess.Popen([str(dotnet), str(ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"),
                                    mode, "--stdio"], cwd=ROOT,
                                   env=dict(os.environ, DOTNET_ROOT=str(dotnet.parent)),
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   text=True, encoding="utf-8")

        def raw_call(method, raw):
            process.stdin.write('{"jsonrpc":"2.0","id":1,"method":' + json.dumps(method)
                                + ',"params":' + raw + '}\n')
            process.stdin.flush()
            return json.loads(process.stdout.readline())

        def call(method, request):
            return raw_call(method, json.dumps(request))

        try:
            discovery = None
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["result"]["tools"]
                found = next(t["inputSchema"] for t in tools if t["name"] == METHOD)
                assert found["required"] == ["schemaVersion", "typeId"]
                assert found["additionalProperties"] is False
                assert found["properties"]["publishedOnly"] == {"type": "boolean", "default": True}
                discovery = Draft202012Validator(found)
            for type_id in SAMPLES:
                for published in (None, True, False):
                    request = {"schemaVersion": VERSION, "typeId": type_id}
                    if published is not None:
                        request["publishedOnly"] = published
                    validators["request"].validate(request)
                    if discovery:
                        discovery.validate(request)
                    reply = call(METHOD, request) if mode == "serve" else call("tools/call", {
                        "name": METHOD, "arguments": request})
                    result = reply["result"]
                    if mode == "mcp":
                        assert not result.get("isError")
                        assert json.loads(result["content"][0]["text"]) == result["structuredContent"]
                        result = result["structuredContent"]
                    validators["response"].validate(result)
                    assert result["dataBuild"] == lock["buildNumber"]
                    assert result["dataSourceSha256"] == lock["sha256"]
                    assert {key: result[key] for key in ("selected", "parent", "children")} == expected(
                        type_id, published is not False), (mode, type_id, published)
            for raw in load("tests/fixtures/type-variations-v1/invalid.json"):
                bad = json.loads(raw)
                semantic = isinstance(bad, dict) and (bad.get("typeId") == 2147483647 or any(
                    raw.count('"' + key + '"') > 1 for key in ("typeId", "schemaVersion", "publishedOnly")))
                for check in (validators["request"], discovery):
                    if check:
                        assert check.is_valid(bad) == semantic, raw
                parameters = raw if mode == "serve" else '{"name":"' + METHOD + '","arguments":' + raw + '}'
                reply = raw_call(METHOD if mode == "serve" else "tools/call", parameters)
                if mode == "serve" or not isinstance(bad, dict):
                    assert reply["error"]["code"] == -32602 and "result" not in reply
                else:
                    assert reply["result"]["isError"] and reply["result"]["structuredContent"]["code"] == -32602
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print("54 real Host/MCP variation responses match pinned source; schema/discovery/strict admission passed.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    execution = parser.add_mutually_exclusive_group(required=True)
    execution.add_argument("--source-only", action="store_true", help="Read-only official source validation, no engine")
    execution.add_argument("--dotnet", type=Path, help="Validate built real Host/MCP including response schemas")
    parser.add_argument("--sde", type=Path)
    args = parser.parse_args()
    lock = load("data/source-lock.json")
    path = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    expected = source_catalog(path, lock)
    if args.dotnet:
        verify_transports(args.dotnet, lock, expected)
    else:
        for type_id in SAMPLES:
            for published in (True, False):
                expected(type_id, published)
        print("Pinned SDE relationships/meta groups and source projection passed; no engine execution or file writes.")


if __name__ == "__main__":
    main()
