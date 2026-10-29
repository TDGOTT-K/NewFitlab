"""Real CLI/MCP skill contract JSON Schema 2020-12 regressions (requires jsonschema4.25.1)."""
import argparse
import json
import os
from pathlib import Path
import subprocess

from jsonschema import Draft202012Validator

ROOT = Path(__file__).resolve().parents[1]


def check_prerequisites(call, mode, tools):
    schema = json.loads((ROOT / "src/NEngine.Host/Fitting/skill-prerequisites-v1.schema.json")
                        .read_text(encoding="utf-8"))
    Draft202012Validator.check_schema(schema)
    validators = {key: Draft202012Validator({"$ref": f"#/$defs/{key}", "$defs": schema["$defs"]})
                  for key in ("request", "response")}
    discovery = next(t["inputSchema"] for t in tools if t["name"] == "skills.adjustPrerequisites") \
        if mode == "mcp" else validators["request"].schema
    Draft202012Validator.check_schema(discovery)

    def invoke(method, parameters):
        return call(method, parameters) if mode == "serve" else call("tools/call", {
            "name": method, "arguments": parameters})["structuredContent"]

    info = invoke("engine.info", {})
    count = 0
    for level in range(6):
        for roots in ([3302], [11084], [20127], []):
            request = {"schemaVersion": "skill-prerequisites-v1", "dataBuild": info["dataBuild"],
                       "dataSourceSha256": info["dataSourceSha256"], "typeIds": roots,
                       "profile": {"defaultLevel": level, "levels": {"3300": 0, "3449": 0}}}
            validators["request"].validate(request)
            Draft202012Validator(discovery).validate(request)
            result = invoke("skills.adjustPrerequisites", request)
            validators["response"].validate(result)
            assert result["profile"]["defaultLevel"] == level
            assert result["profile"]["levels"]["3449"] == 0
            assert all(r["fromLevel"] < r["toLevel"] for r in result["raisedSkills"])
            assert result["complete"] == (not result["unavailable"])
            again = invoke("skills.adjustPrerequisites", dict(request, profile=result["profile"]))
            validators["response"].validate(again)
            assert again["raisedSkills"] == [] and again["profile"] == result["profile"]
            count += 2
    for field, value in (("profile", None), ("profile", {"defaultLevel": 0, "levels": {"03302": 1}}),
                         ("typeIds", [3302, 3302]), ("typeIds", list(range(1, 2002))),
                         ("typeIds", [None]), ("dataSourceSha256", "bad"), ("unexpected", True)):
        bad = dict(request, **{field: value})
        assert not validators["request"].is_valid(bad)
        assert not Draft202012Validator(discovery).is_valid(bad)
    return count


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--prerequisites", action="store_true", help="Check only skill-prerequisites-v1.")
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
            tools = []
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["tools"]
                discovery = next(t["inputSchema"] for t in tools if t["name"] == "skills.projectPoints")
                Draft202012Validator.check_schema(discovery)
            else:
                discovery = validators["request"].schema
            if args.prerequisites:
                count += check_prerequisites(call, mode, tools)
                continue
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
    version = "skill-prerequisites-v1" if args.prerequisites else "skill-points-v1"
    print(f"{count} real CLI/Host/MCP responses passed {version} and discovery schema validation")


if __name__ == "__main__":
    main()
