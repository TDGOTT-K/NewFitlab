"""Real Host/MCP capacitor-usage-v1/discovery schema and strict legacy response validation."""
import argparse
import copy
import json
import os
from pathlib import Path
import subprocess

from jsonschema import Draft202012Validator
from referencing import Registry, Resource

ROOT = Path(__file__).resolve().parents[1]
METHOD = "fit.capacitorUsage"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    args = parser.parse_args()
    folder = ROOT / "src/NEngine.Host/Fitting"
    usage, legacy = [json.loads((folder / name).read_text(encoding="utf-8")) for name in
                     ("capacitor-usage-v1.schema.json", "fit-eval-v1.schema.json")]
    registry = Registry()
    for schema in (usage, legacy):
        Draft202012Validator.check_schema(schema)
        registry = registry.with_resource(schema["$id"], Resource.from_contents(schema))

    def validator(schema, definition):
        return Draft202012Validator({"$ref": schema["$id"] + "#/$defs/" + definition}, registry=registry)

    request_schema, response_schema = (validator(usage, key) for key in ("request", "response"))
    fit_response = validator(legacy, "response")
    samples = json.loads((ROOT / "tests/fixtures/capacitor-usage-v1/pyfa.json").read_text("utf-8"))["samples"]
    count = 0
    for mode in ("serve", "mcp"):
        cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
        process = subprocess.Popen([str(args.dotnet), str(cli), mode, "--stdio"], cwd=ROOT,
                                   env=dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent)),
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   text=True, encoding="utf-8")

        def call(method, params):
            process.stdin.write(json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": params}) + "\n")
            process.stdin.flush()
            return json.loads(process.stdout.readline())

        def invoke(method, params):
            if mode == "serve":
                return call(method, params)["result"]
            tool = call("tools/call", {"name": method, "arguments": params})["result"]
            assert not tool.get("isError"), tool
            assert tool["structuredContent"] == json.loads(tool["content"][0]["text"])
            return tool["structuredContent"]

        try:
            discovery = None
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["result"]["tools"]
                discovery = Draft202012Validator(next(t["inputSchema"] for t in tools if t["name"] == METHOD))
                Draft202012Validator.check_schema(discovery.schema)
            for sample in samples:
                request = {"schemaVersion": "capacitor-usage-v1", "fit": sample["request"]}
                request_schema.validate(request)
                if discovery:
                    discovery.validate(request)
                before = invoke("fit.evaluate", request["fit"])
                result = invoke(METHOD, request)
                response_schema.validate(result)
                assert result["complete"] and result["totalOwnUsageGjPerSecond"] >= 0
                fit_response.validate(before)
                assert "cap.stability" in before["unsupported"]
                assert before == invoke("fit.evaluate", request["fit"])
                count += 1
            # Real unsupported activation + unloaded laser, not synthetic numeric reference answers.
            for module in ({"rack": "med", "index": 0, "typeId": 3244, "state": "active"},
                           {"rack": "high", "index": 0, "typeId": 3017, "state": "active"}):
                incomplete = copy.deepcopy(request)
                incomplete["fit"]["modules"] = [module]
                result = invoke(METHOD, incomplete)
                response_schema.validate(result)
                assert not result["complete"] and result["totalOwnUsageGjPerSecond"] is None
            for bad in ({}, {"schemaVersion": "bad", "fit": request["fit"]},
                        dict(request, extra=True), dict(request, fit=None)):
                assert not request_schema.is_valid(bad)
                if discovery:
                    assert not discovery.is_valid(bad)
                rejected = call(METHOD, bad) if mode == "serve" else call("tools/call", {
                    "name": METHOD, "arguments": bad})
                assert rejected["error"]["code"] == -32602 if mode == "serve" else rejected["result"]["isError"]
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print(f"{count} native-sample Host/MCP responses + incomplete/admission controls validate; legacy unchanged")


if __name__ == "__main__":
    main()
