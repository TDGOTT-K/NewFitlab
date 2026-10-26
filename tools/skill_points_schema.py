"""Real CLI/MCP skill-points-v1 JSON Schema 2020-12 regression (requires jsonschema4.25.1)."""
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
    args = parser.parse_args()
    schema = json.loads((ROOT / "src/NEngine.Host/Fitting/skill-points-v1.schema.json").read_text(encoding="utf-8"))
    Draft202012Validator.check_schema(schema)
    validators = {key: Draft202012Validator({"$ref": f"#/$defs/{key}", "$defs": schema["$defs"]})
                  for key in ("request", "response")}
    count = 0
    env = dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent))
    for mode in ("serve", "mcp"):
        process = subprocess.Popen([str(args.dotnet), str(ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"),
                                    mode, "--stdio"], cwd=ROOT, env=env, stdin=subprocess.PIPE,
                                   stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8")

        def call(method, parameters):
            process.stdin.write(json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": parameters}) + "\n")
            process.stdin.flush()
            return json.loads(process.stdout.readline())["result"]

        try:
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["tools"]
                discovery = next(t["inputSchema"] for t in tools if t["name"] == "skills.projectPoints")
                Draft202012Validator.check_schema(discovery)
            else:
                discovery = validators["request"].schema
            for level in range(6):
                for points in (None, 0, 2, 3, 8001, 9007199254740991):
                    request = {"schemaVersion": "skill-points-v1", "skills": [
                        {"typeId": i, "level": level, "reportedSkillPoints": points}
                        for i in (3300, 3408, 11015, 20127, 587, 2147483647)]}
                    validators["request"].validate(request)
                    Draft202012Validator(discovery).validate(request)
                    result = call("skills.projectPoints", request) if mode == "serve" else call("tools/call", {
                        "name": "skills.projectPoints", "arguments": request})["structuredContent"]
                    validators["response"].validate(result)
                    assert [r["reportedSkillPoints"] for r in result["skills"]] == [points] * 6
                    assert result["minimumTotal"] is None and result["complete"] is False
                    count += 1
            for row in (None, {}, {"typeId": 3300, "level": 6}, {"typeId": 3300, "level": 1.5},
                        {"typeId": 3300, "level": 1, "reportedSkillPoints": -1}):
                bad = {"schemaVersion": "skill-points-v1", "skills": [row]}
                assert not validators["request"].is_valid(bad)
                assert not Draft202012Validator(discovery).is_valid(bad)
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            if process.returncode or error:
                raise RuntimeError(f"CLI {mode} exited {process.returncode}: {error}")
    print(f"{count} real CLI/Host/MCP responses passed skill-points-v1 and discovery schema validation")


if __name__ == "__main__":
    main()
