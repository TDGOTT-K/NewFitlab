"""Verify actual CLI/Host/MCP market-taxonomy-v1 schemas and every relationship against the pinned SDE."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import zipfile

from jsonschema import Draft202012Validator

ROOT = Path(__file__).resolve().parents[1]
VERSION = "market-taxonomy-v1"
LANGUAGES = ("en", "zh", "ja", "de", "ru", "fr")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--sde", type=Path)
    args = parser.parse_args()
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    source = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    assert hashlib.sha256(source.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(source) as archive:
        nodes = [json.loads(line) for line in archive.read("marketGroups.jsonl").splitlines()]
        types = [json.loads(line) for line in archive.read("types.jsonl").splitlines()]
    expected_nodes = [{"marketGroupId": n["_key"], "parentGroupId": n.get("parentGroupID"),
                       "names": {k: n["name"][k] for k in LANGUAGES if k in n["name"]}}
                      for n in sorted(nodes, key=lambda n: n["_key"])]
    expected_types = {t["_key"]: {"typeId": t["_key"], "status": "member" if "marketGroupID" in t else "noMarketGroup",
                                   "marketGroupId": t.get("marketGroupID")} for t in types}
    expected_types[2147483647] = {"typeId": 2147483647, "status": "unknownType", "marketGroupId": None}
    schema_path = ROOT / "src/NEngine.Host/Fitting/market-taxonomy-v1.schema.json"
    schema = json.loads(schema_path.read_text(encoding="utf-8"))
    Draft202012Validator.check_schema(schema)
    validators = {key: Draft202012Validator({"$ref": f"#/$defs/{key}", "$defs": schema["$defs"]})
                  for key in ("groupsRequest", "groupsResponse", "membershipRequest", "membershipResponse")}
    count = 0
    for mode in ("serve", "mcp"):
        cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
        env = dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent))
        process = subprocess.Popen([str(args.dotnet), str(cli), mode, "--stdio"], cwd=ROOT, env=env,
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   text=True, encoding="utf-8")

        def call(method, parameters):
            process.stdin.write(json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": parameters}) + "\n")
            process.stdin.flush()
            return json.loads(process.stdout.readline())

        try:
            tools = {}
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = {t["name"]: t["inputSchema"] for t in call("tools/list", {})["result"]["tools"]}

            def invoke(method, request, kind):
                validators[kind + "Request"].validate(request)
                if tools:
                    Draft202012Validator.check_schema(tools[method])
                    Draft202012Validator(tools[method]).validate(request)
                reply = call(method, request) if mode == "serve" else call("tools/call", {
                    "name": method, "arguments": request})
                result = reply["result"] if mode == "serve" else reply["result"]["structuredContent"]
                validators[kind + "Response"].validate(result)
                assert result["dataBuild"] == lock["buildNumber"] and result["dataSourceSha256"] == lock["sha256"]
                return result

            result = invoke("catalog.marketGroups", {"schemaVersion": VERSION}, "groups")
            assert result["nodes"] == expected_nodes
            count += 1
            all_ids = sorted(expected_types)
            for ids in ([], [587], *[all_ids[i:i + 500] for i in range(0, len(all_ids), 500)]):
                result = invoke("catalog.marketMembership", {"schemaVersion": VERSION, "typeIds": ids}, "membership")
                assert result["types"] == [expected_types[i] for i in ids]
                count += 1
            for bad in ({}, {"schemaVersion": "bad", "typeIds": []}, {"schemaVersion": VERSION, "typeIds": None},
                        *[{"schemaVersion": VERSION, "typeIds": ids} for ids in
                          ([587, 587], [-1], [1.5], ["587"], [None], list(range(501)))]):
                assert not validators["membershipRequest"].is_valid(bad)
                if tools:
                    assert not Draft202012Validator(tools["catalog.marketMembership"]).is_valid(bad)
                reply = call("catalog.marketMembership", bad) if mode == "serve" else call("tools/call", {
                    "name": "catalog.marketMembership", "arguments": bad})
                if mode == "serve":
                    assert reply["error"]["code"] == -32602
                else:
                    assert reply["result"]["isError"]
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print(f"{count} real Host/MCP schema responses match all {len(nodes)} SDE nodes "
          f"and {len(types)} memberships/statuses")


if __name__ == "__main__":
    main()
