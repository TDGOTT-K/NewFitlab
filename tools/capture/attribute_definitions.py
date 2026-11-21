"""Capture new official metadata controls or verify them and actual Host/MCP; never deletes or overwrites."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parents[2]
FIXTURE = ROOT / "tests/fixtures/attribute-info-v1/source.json"
VERSION = "attribute-info-v1"
METHOD = "catalog.attribute"
SOURCE = "official-sde:dogmaAttributes+dogmaUnits"
LANGUAGES = ("en", "zh", "ja", "de", "ru", "fr")
SAMPLES = (2, 4, 18, 20, 37, 48, 50, 51, 64, 458, 552)


def load(path):
    return json.loads(path.read_text("utf-8"))


def validator(schema, name):
    from jsonschema import Draft202012Validator
    return Draft202012Validator({"$ref": f"#/$defs/{name}", "$defs": schema["$defs"]})


def capture(path, lock):
    with path.open("rb") as stream:
        digest = hashlib.sha256()
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
        assert digest.hexdigest() == lock["sha256"], "SDE hash mismatch"
    with zipfile.ZipFile(path) as archive:
        def rows(table):
            with archive.open(table + ".jsonl") as stream:
                return {row["_key"]: row for line in stream if (row := json.loads(line))}
        attributes, units = rows("dogmaAttributes"), rows("dogmaUnits")

    def names(row):
        return {key: value for key, value in row.get("displayName", {}).items() if key in LANGUAGES}

    def reference(row, key):
        value = row.get(key, -1)
        return value if value >= 0 else None

    def project(attribute_id):
        row = attributes[attribute_id]
        unit_id = reference(row, "unitID")
        return {"attributeId": attribute_id,
                "info": {"name": row["name"], "displayName": names(row), "unitId": unit_id,
                         "unit": None if unit_id is None else {"displayName": names(units[unit_id])}},
                "definition": {"defaultValue": row["defaultValue"], "stackable": row["stackable"],
                               "highIsGood": row["highIsGood"],
                               "minAttributeId": reference(row, "minAttributeID"),
                               "maxAttributeId": reference(row, "maxAttributeID")}}

    return {"source": SOURCE, "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"],
            "sourceUrl": lock["sourceUrl"], "samples": [project(attribute_id) for attribute_id in SAMPLES]}


def check_schemas(controls, schema, invalid):
    from jsonschema import Draft202012Validator
    Draft202012Validator.check_schema(schema)
    request, response = (validator(schema, name) for name in ("request", "response"))
    for sample in controls["samples"]:
        request.validate({"schemaVersion": VERSION, "attributeId": sample["attributeId"]})
        response.validate({"schemaVersion": VERSION, "engineVersion": "schema-probe", "source": SOURCE,
                           "dataBuild": controls["dataBuild"], "dataSourceSha256": controls["dataSourceSha256"],
                           "semantics": "static-attribute-definition", **sample})
    for raw in invalid:
        value = json.loads(raw)
        # Schema cannot know the imported ID set or duplicate members lost by parsing.
        semantic = isinstance(value, dict) and (value.get("attributeId") == 2147483647
                                               or raw.count('"attributeId"') > 1
                                               or raw.count('"schemaVersion"') > 1)
        assert request.is_valid(value) == semantic, raw


def verify_transports(dotnet, controls, schema, invalid):
    from jsonschema import Draft202012Validator
    legacy = load(ROOT / "src/NEngine.Host/Fitting/fit-eval-v1.schema.json")
    for mode in ("serve", "mcp"):
        cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
        process = subprocess.Popen([str(dotnet), str(cli), mode, "--stdio"], cwd=ROOT,
                                   env=dict(os.environ, DOTNET_ROOT=str(dotnet.parent)),
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   text=True, encoding="utf-8")

        def raw_call(method, params):
            process.stdin.write('{"jsonrpc":"2.0","id":1,"method":' + json.dumps(method)
                                + ',"params":' + params + '}\n')
            process.stdin.flush()
            return json.loads(process.stdout.readline())

        def call(method, params):
            return raw_call(method, json.dumps(params))

        def invoke(method, params):
            reply = call(method, params) if mode == "serve" else call("tools/call", {
                "name": method, "arguments": params})
            result = reply["result"]
            if mode == "serve":
                return result
            assert json.loads(result["content"][0]["text"]) == result["structuredContent"]
            return result["structuredContent"]

        try:
            discovery = None
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["result"]["tools"]
                discovered = next(tool["inputSchema"] for tool in tools if tool["name"] == METHOD)
                Draft202012Validator.check_schema(discovered)
                discovery = Draft202012Validator(discovered)
            engine = invoke("engine.info", {})
            for sample in controls["samples"]:
                params = {"schemaVersion": VERSION, "attributeId": sample["attributeId"]}
                if discovery:
                    discovery.validate(params)
                result = invoke(METHOD, params)
                validator(schema, "response").validate(result)
                assert result == {"schemaVersion": VERSION, "engineVersion": engine["engineVersion"],
                                  "dataBuild": controls["dataBuild"],
                                  "dataSourceSha256": controls["dataSourceSha256"], "source": SOURCE,
                                  "semantics": "static-attribute-definition", **sample}
            for raw in invalid:
                value = json.loads(raw)
                if discovery:
                    assert discovery.is_valid(value) == validator(schema, "request").is_valid(value), raw
                params = raw if mode == "serve" else '{"name":"' + METHOD + '","arguments":' + raw + '}'
                reply = raw_call(METHOD if mode == "serve" else "tools/call", params)
                if mode == "serve" or not isinstance(value, dict):
                    assert reply["error"]["code"] == -32602 and "result" not in reply
                else:
                    assert reply["result"]["isError"] and reply["result"]["structuredContent"]["code"] == -32602
            for golden in load(ROOT / "tests/fixtures/fit-eval-v1/catalog.response.json"):
                result = invoke("catalog.type", golden["request"])
                validator(legacy, "catalogTypeInfo").validate(result)
                assert result == golden["response"]
            result = invoke("fit.evaluate", load(ROOT / "tests/fixtures/fit-eval-v1/rifter.request.json"))
            validator(legacy, "response").validate(result)
            result["engineVersion"] = "__ENGINE_VERSION__"
            assert result == load(ROOT / "tests/fixtures/fit-eval-v1/rifter.response.json")
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print("Actual Host/MCP controls, discovery, strict admission and unchanged catalog/fit goldens passed.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path)
    parser.add_argument("--output", type=Path, help="Create new controls exclusively; never overwrite an existing file")
    parser.add_argument("--schemas", action="store_true", help="Also validate schemas (requires jsonschema)")
    parser.add_argument("--dotnet", type=Path, help="Additionally verify real built Host/MCP child processes")
    args = parser.parse_args()
    lock = load(ROOT / "data/source-lock.json")
    path = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    controls = capture(path, lock)
    schema = load(ROOT / "src/NEngine.Host/Fitting/attribute-info-v1.schema.json")
    invalid = load(ROOT / "tests/fixtures/attribute-info-v1/invalid.json")
    if args.schemas or args.dotnet:
        check_schemas(controls, schema, invalid)
    if args.output:
        with args.output.open("x", encoding="utf-8", newline="\n") as stream:
            stream.write(json.dumps(controls, ensure_ascii=False, indent=2) + "\n")
    else:
        assert controls == load(FIXTURE), "Retained controls differ from pinned official source"
    print(f"{len(controls['samples'])} pinned official metadata controls captured/verified; "
          "no fitted-reference credit.")
    if args.dotnet:
        verify_transports(args.dotnet, controls, schema, invalid)


if __name__ == "__main__":
    main()
