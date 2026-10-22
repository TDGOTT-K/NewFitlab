"""Generate/verify script-free combat-replay-v1 stdio goldens from the built CLI.

Usage: python tools/combat_golden.py [--write]. Engine version, session UUID and
content-bound rule-set identity are placeholders; simulation numbers are untouched.
"""
import json
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
FIXTURES = ROOT / "tests/fixtures/combat-replay-v1"


def normalized(value):
    if isinstance(value, list):
        return [normalized(v) for v in value]
    if not isinstance(value, dict):
        return value
    placeholders = {"sessionId": "__SESSION_ID__", "engineVersion": "__ENGINE_VERSION__",
                    "ruleSetId": "__RULE_SET_ID__"}
    return {k: (v if k == "sessionId" and v == "missing" else placeholders.get(k, normalized(v)))
            for k, v in value.items()}


def main():
    write = sys.argv[1:] == ["--write"]
    if sys.argv[1:] not in ([], ["--write"]):
        raise SystemExit("Usage: python tools/combat_golden.py [--write]")
    sdk = os.environ.get("NENGINE_DOTNET_ROOT", os.environ.get("DOTNET_ROOT"))
    exe = Path(sdk) / ("dotnet.exe" if os.name == "nt" else "dotnet") if sdk else Path("dotnet")
    cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
    with subprocess.Popen([str(exe), str(cli), "serve", "--stdio"], cwd=ROOT, text=True,
                          encoding="utf-8", stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE) as process:
        request_id = 0

        def query(method, params):
            nonlocal request_id
            request_id += 1
            request = {"jsonrpc": "2.0", "id": request_id, "method": method, "params": params}
            process.stdin.write(json.dumps(request) + "\n")
            process.stdin.flush()
            response = json.loads(process.stdout.readline())
            assert response["id"] == request_id, response
            return response

        def golden(name, value):
            path = FIXTURES / name
            value = normalized(value)
            if write:
                path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
            else:
                expected = json.loads(path.read_text(encoding="utf-8"))
                if name == "step.response.json":
                    # Accounting includes the header's build-dependent engineVersion length.
                    assert value.get("recordBytes", 0) > 0
                    expected.pop("recordBytes", None)
                    value.pop("recordBytes", None)
                assert expected == value, name

        source = json.loads((FIXTURES / "rifter.request.json").read_text(encoding="utf-8"))
        opened = query("scenario.open", source)["result"]
        session = opened["sessionId"]
        golden("rifter.response.json", opened)
        op = "00000000-0000-4000-8000-000000000001"
        applied = query("scenario.apply", {"sessionId": session, "opId": op, "expectedRevision": 0,
                                            "owner": "red", "commands": []})["result"]
        golden("apply.response.json", applied)
        step_op = "00000000-0000-4000-8000-000000000002"
        step = query("scenario.step", {"sessionId": session, "opId": step_op,
                                       "expectedRevision": 1, "ticks": 2})["result"]
        golden("step.response.json", step)
        golden("frames.response.json", query("scenario.frames", {"sessionId": session,
                                                                  "fromTick": 0, "toTick": 2})["result"])
        golden("observe.response.json", query("scenario.observe", {"sessionId": session, "owner": "red"})["result"])
        errors = []
        for method, params in [
            ("scenario.step", {"sessionId": session, "opId": "00000000-0000-4000-8000-000000000003",
                               "expectedRevision": 0}),
            ("scenario.apply", {"sessionId": session, "opId": "00000000-0000-4000-8000-000000000004",
                                "expectedRevision": 2, "owner": "red", "source": {"main.js": "bad("}}),
            ("scenario.frames", {"sessionId": "missing", "fromTick": 0, "toTick": 0}),
            ("scenario.step", {"sessionId": session, "opId": "not-a-uuid", "expectedRevision": 2}),
        ]:
            errors.append({"method": method, "params": params, "error": query(method, params)["error"]})
        golden("errors.json", errors)
        query("scenario.close", {"sessionId": session})
        process.stdin.close()
        assert process.wait(timeout=30) == 0, process.stderr.read()
    print("combat-replay-v1 golden fixtures " + ("generated." if write else "match."))


if __name__ == "__main__":
    main()
