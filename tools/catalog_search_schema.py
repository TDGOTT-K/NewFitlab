"""Validate real Host/MCP catalog.search Int32/null filters against published and discovered schemas."""
import argparse
import json
import os
from pathlib import Path
import subprocess

from jsonschema import Draft202012Validator

ROOT = Path(__file__).resolve().parents[1]
FIELDS = ("groupId", "categoryId")
VALID = (None, -2147483648, -1, 0, 25, 6, 2147483646, 2147483647)
INVALID = (-2147483649, 2147483648, 1.5, "25", True, [], {})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    args = parser.parse_args()
    schema = json.loads((ROOT / "src/NEngine.Host/Fitting/fit-eval-v1.schema.json").read_text(encoding="utf-8"))
    Draft202012Validator.check_schema(schema)
    validators = {key: Draft202012Validator({"$ref": f"#/$defs/{key}", "$defs": schema["$defs"]})
                  for key in ("catalogSearchRequest", "catalogPage")}
    published = validators["catalogSearchRequest"]
    responses = []
    count = 0
    for mode in ("serve", "mcp"):
        cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
        process = subprocess.Popen([str(args.dotnet), str(cli), mode, "--stdio"], cwd=ROOT,
                                   env=dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent)),
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   text=True, encoding="utf-8")

        def call(method, parameters):
            process.stdin.write(json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": parameters}) + "\n")
            process.stdin.flush()
            return json.loads(process.stdout.readline())

        try:
            discovery = published
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["result"]["tools"]
                discovered = next(t["inputSchema"] for t in tools if t["name"] == "catalog.search")
                Draft202012Validator.check_schema(discovered)
                discovery = Draft202012Validator(discovered)

            def search(request, accepted=True):
                nonlocal count
                assert published.is_valid(request) == accepted, ("published", request)
                assert discovery.is_valid(request) == accepted, ("discovery", request)
                reply = call("catalog.search", request) if mode == "serve" else call("tools/call", {
                    "name": "catalog.search", "arguments": request})
                if not accepted:
                    error = reply["error"] if mode == "serve" else reply["result"]["structuredContent"]
                    assert error["code"] == -32602
                    if mode == "serve":
                        assert "result" not in reply
                    else:
                        assert reply["result"]["isError"] and "types" not in error
                    count += 1
                    return None
                result = reply["result"] if mode == "serve" else reply["result"]["structuredContent"]
                validators["catalogPage"].validate(result)
                responses.append(result)
                count += 1
                return result

            baseline = search({"query": "Rifter", "groupId": 25, "categoryId": 6})
            assert baseline["total"] == 1 and baseline["types"][0]["typeId"] == 587
            unfiltered = search({"query": "Rifter"})
            assert search({"query": "Rifter", "groupId": None, "categoryId": None}) == unfiltered
            for field in FIELDS:
                for value in VALID:
                    result = search({"query": "Rifter", "groupId": 25, "categoryId": 6, field: value})
                    expected = baseline if value is None or value == baseline["types"][0][field] else {
                        "total": 0, "offset": 0, "types": []}
                    assert result == expected, (mode, field, value)
                for value in INVALID:
                    search({"query": "Rifter", field: value}, accepted=False)
            assert search({"query": "Rifter", "groupId": 25, "categoryId": 7})["total"] == 0
            assert search({"query": "Rifter", "groupId": -1, "offset": 3}) == {
                "total": 0, "offset": 3, "types": []}
            names = baseline["types"][0]["names"]
            assert set(names) == {"en", "zh", "ja", "de", "ru", "fr"}
            for name in names.values():
                assert search({"query": name, "groupId": 25, "categoryId": 6}) == baseline
            full = search({"query": "炮", "prefix": False, "categoryId": 7, "limit": 500})
            assert full["total"] == len(full["types"]) > 3
            ids = [t["typeId"] for t in full["types"]]
            assert len(set(ids)) == len(ids)
            assert full["types"] == sorted(full["types"], key=lambda t: (t["name"].lower(), t["typeId"]))
            assert all(t["published"] and t["categoryId"] == 7 for t in full["types"])
            page = search({"query": "炮", "prefix": False, "categoryId": 7, "offset": 1, "limit": 2})
            assert page == {"total": full["total"], "offset": 1, "types": full["types"][1:3]}
            assert search({"query": "炮", "prefix": False, "categoryId": 7, "offset": full["total"]}) == {
                "total": full["total"], "offset": full["total"], "types": []}
            unpublished = search({"query": "Rifter", "publishedOnly": False, "groupId": 25, "categoryId": 6})
            assert baseline["types"][0] in unpublished["types"]
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    midpoint = len(responses) // 2
    assert responses[:midpoint] == responses[midpoint:], "Host/MCP results differ"
    print(f"{count} actual Host/MCP requests passed published/discovery schema and filter/page regressions")


if __name__ == "__main__":
    main()
