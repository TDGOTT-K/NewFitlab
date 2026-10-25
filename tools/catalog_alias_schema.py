"""Actual catalog alias stdio/MCP/schema regression; optional unmodified wire transcript, not GUI E2E."""
import argparse
import json
import os
from pathlib import Path
import subprocess

from jsonschema import Draft202012Validator

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--raw", type=Path)
    args = parser.parse_args()
    schema = json.loads((ROOT / "src/NEngine.Host/Fitting/fit-eval-v1.schema.json").read_text(encoding="utf-8"))
    Draft202012Validator.check_schema(schema)
    validators = {key: Draft202012Validator({"$ref": f"#/$defs/{key}", "$defs": schema["$defs"]})
                  for key in ("catalogSearchRequest", "catalogPage")}
    transcript = None
    if args.raw:
        args.raw.parent.mkdir(parents=True, exist_ok=True)
        transcript = args.raw.open("x", encoding="utf-8")
    count = 0
    env = dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent))
    try:
        for mode in ("serve", "mcp"):
            process = subprocess.Popen([str(args.dotnet),
                                        str(ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"), mode,
                                        "--stdio"], cwd=ROOT, env=env, stdin=subprocess.PIPE,
                                       stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8")

            def call(method, params):
                wire = json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": params}, ensure_ascii=False)
                process.stdin.write(wire + "\n")
                process.stdin.flush()
                line = process.stdout.readline()
                if transcript:
                    transcript.write(json.dumps({"mode": mode, "request": json.loads(wire),
                                                 "response": json.loads(line)}, ensure_ascii=False) + "\n")
                response = json.loads(line)
                assert "error" not in response, response
                return response["result"]

            def search(request):
                nonlocal count
                validators["catalogSearchRequest"].validate(request)
                Draft202012Validator(discovery).validate(request)
                result = call("catalog.search", request) if mode == "serve" else call("tools/call", {
                    "name": "catalog.search", "arguments": request})
                if mode == "mcp":
                    assert result["structuredContent"] == json.loads(result["content"][0]["text"])
                    result = result["structuredContent"]
                validators["catalogPage"].validate(result)
                assert len({t["typeId"] for t in result["types"]}) == len(result["types"])
                count += 1
                return result

            try:
                if mode == "mcp":
                    call("initialize", {"protocolVersion": "2025-06-18"})
                    discovery = next(t["inputSchema"] for t in call("tools/list", {})["tools"]
                                     if t["name"] == "catalog.search")
                else:
                    discovery = schema["$defs"]["catalogSearchRequest"]
                assert set(discovery["properties"]) == {
                    "query", "prefix", "groupId", "categoryId", "publishedOnly", "offset", "limit"}
                for query in ("裂谷级", "裂谷級", "裂谷", "rIfTeR", "リフター", "Рифтер", "炮", "ü", "é"):
                    for prefix in (False, True):
                        page = search({"query": query, "prefix": prefix, "limit": 500})
                        if query in ("裂谷级", "裂谷級", "裂谷", "rIfTeR"):
                            assert 587 in [t["typeId"] for t in page["types"]]
                for field in ("groupId", "categoryId"):
                    assert search({"query": "裂谷級", field: 999999})["total"] == 0
                assert search({"query": " 裂谷級 "})["total"] == 0
                assert search({"query": "谷級", "prefix": True})["total"] == 0
                assert 587 in [t["typeId"] for t in search({"query": "谷級", "prefix": False})["types"]]
                request = {"query": "級", "prefix": False, "categoryId": 6, "limit": 500}
                first = search(request)
                all_types = list(first["types"])
                while len(all_types) < first["total"]:
                    page = search(dict(request, offset=len(all_types)))
                    assert page["total"] == first["total"] and page["types"]
                    all_types.extend(page["types"])
                ids = [t["typeId"] for t in all_types]
                assert len(set(ids)) == len(ids) == first["total"]
                assert all(t["published"] and t["categoryId"] == 6 for t in all_types)
                for offset in (0, 1, first["total"] - 1, first["total"], first["total"] + 1):
                    page = search(dict(request, offset=offset, limit=1))
                    assert page == {"total": first["total"], "offset": offset, "types": all_types[offset:offset + 1]}
                assert search({})["types"]
            finally:
                process.stdin.close()
                process.wait(timeout=30)
                error = process.stderr.read()
                if process.returncode or error:
                    raise RuntimeError(f"CLI {mode} exited {process.returncode}: {error}")
    finally:
        if transcript:
            transcript.close()
    print(f"{count} actual catalog.search Host/MCP responses passed unchanged wire shape and schema checks")


if __name__ == "__main__":
    main()
