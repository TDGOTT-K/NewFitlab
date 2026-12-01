"""Validate successful scenario.open fixtures against live MCP discovery (requires jsonschema)."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]


def fixtures():
    catalogs = json.loads((ROOT / "cases/mcp-station-catalogs.json").read_text(encoding="utf-8"))
    for name in catalogs:
        catalog = f"cases/{name}"
        for case in json.loads((ROOT / catalog).read_text(encoding="utf-8")):
            yield f"{catalog}:{case['id']}", case["input"]
    directional = "tests/fixtures/combat-replay-v1/directional-contacts.json"
    yield directional, json.loads((ROOT / directional).read_text(encoding="utf-8"))["input"]


def stdio(dotnet, *calls):
    cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
    calls = (("initialize", {"protocolVersion": "2025-06-18"}), *calls)
    requests = "".join(json.dumps({"jsonrpc": "2.0", "id": i, "method": method, "params": params}) + "\n"
                       for i, (method, params) in enumerate(calls, start=1))
    run = subprocess.run([str(dotnet), str(cli), "mcp", "--stdio"], cwd=ROOT,
                         env=dict(os.environ, DOTNET_ROOT=str(dotnet.parent)), input=requests,
                         capture_output=True, encoding="utf-8", timeout=30)
    if run.returncode:
        raise SystemExit(f"MCP CLI exited {run.returncode}: {run.stderr or run.stdout}")
    replies = {reply["id"]: reply for reply in map(json.loads, run.stdout.splitlines())}
    for request_id, (method, _) in enumerate(calls, start=1):
        if "result" not in replies.get(request_id, {}):
            raise SystemExit(f"MCP {method} failed: {replies.get(request_id, run.stderr)}")
    return [replies[i]["result"] for i in range(2, len(calls) + 1)]


def discovery_schema(dotnet):
    listed, = stdio(dotnet, ("tools/list", {}))
    schema, = (tool["inputSchema"] for tool in listed["tools"] if tool["name"] == "scenario.open")
    return schema


def validation_errors(schema, samples):
    from jsonschema import Draft202012Validator

    Draft202012Validator.check_schema(schema)
    validator = Draft202012Validator(schema)
    return [(fixture, error.json_path, error.message)
            for fixture, request in samples for error in validator.iter_errors(request)]


def validate(schema):
    samples = list(fixtures())
    failures = validation_errors(schema, samples)
    if failures:
        raise SystemExit("\n".join(f"{fixture} {path}: {message}" for fixture, path, message in failures))
    print(f"{len(samples)} scenario.open fixtures validate against MCP tools/list")

    narrowed = dict(schema, allOf=[*schema.get("allOf", []), {"properties": {"durationSeconds": {"maximum": 14}}}])
    failures = validation_errors(narrowed, samples)
    paid = "cases/docking-cycle-681.json:paid-armor-stop-then-dock-681"
    if (paid, "$.durationSeconds") not in [(fixture, path) for fixture, path, _ in failures]:
        raise SystemExit(f"Negative control did not reject {paid} $.durationSeconds: {failures}")
    print(f"Negative control rejects {paid} $.durationSeconds")


def validate_rule_set_id(dotnet, schema):
    _, request = list(fixtures())[-1]
    request = {key: value for key, value in request.items() if key != "ruleSetId"}

    def open_call(arguments):
        return "tools/call", {"name": "scenario.open", "arguments": arguments}

    def manifest_id(reply):
        if reply.get("isError"):
            raise SystemExit(f"scenario.open failed: {reply['structuredContent']}")
        return reply["structuredContent"]["manifest"]["ruleSetId"]

    omitted, explicit_null = stdio(dotnet, open_call(request), open_call(dict(request, ruleSetId=None)))
    active = manifest_id(omitted)
    if not re.fullmatch(r"sha256:[0-9a-f]{64}", active) or manifest_id(explicit_null) != active:
        raise SystemExit("Omission and null must return the same canonical manifest.ruleSetId")
    wrong = active[:-1] + ("0" if active[-1] != "0" else "1")
    malformed = ("sha256:bad", "sha256:" + "A" * 64, active + "\n")
    valid = [request, *(dict(request, ruleSetId=value) for value in (None, active, wrong))]
    invalid = [(value, dict(request, ruleSetId=value)) for value in malformed]
    failures = validation_errors(schema, enumerate(valid))
    if failures or any(not validation_errors(schema, [sample]) for sample in invalid):
        raise SystemExit(f"ruleSetId discovery does not describe the optional canonical ID: {failures}")
    description = schema["properties"]["ruleSetId"].get("description", "")
    if "exactly match" not in description or "manifest.ruleSetId" not in description:
        raise SystemExit("ruleSetId discovery must explain how to select the active ID")

    matched, *rejected = stdio(dotnet, *(open_call(dict(request, ruleSetId=value))
                                         for value in (active, malformed[0], wrong)))
    if manifest_id(matched) != active:
        raise SystemExit("Reopening with manifest.ruleSetId returned a different ID")
    for reply in rejected:
        error = reply["structuredContent"]
        if not reply.get("isError") or (error["code"], error["message"], error["data"]["path"]) != (
                -32008, "VERSION_MISMATCH", "ruleSetId"):
            raise SystemExit(f"Expected ruleSetId VERSION_MISMATCH: {error}")
    print("scenario.open ruleSetId discovery and admission verified over MCP stdio")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--install-dependency", action="store_true", help="Use a temporary pinned jsonschema install")
    args = parser.parse_args()
    dotnet = args.dotnet.resolve()
    if not args.install_dependency:
        schema = discovery_schema(dotnet)
        validate(schema)
        validate_rule_set_id(dotnet, schema)
        return

    # Keep runner Python unchanged and let the child release native modules before Windows removes the directory.
    with TemporaryDirectory(prefix="scenario-open-schema-") as target:
        subprocess.run([sys.executable, "-B", "-m", "pip", "install", "--disable-pip-version-check",
                        "--no-cache-dir", "--no-compile", "--only-binary=:all:", "--target", target,
                        "jsonschema==4.25.1"], check=True)
        result = subprocess.run([sys.executable, "-B", __file__, "--dotnet", str(dotnet)],
                                env=dict(os.environ, PYTHONPATH=target))
    raise SystemExit(result.returncode)


if __name__ == "__main__":
    main()
