"""Validate successful scenario.open fixtures against live MCP discovery (requires jsonschema)."""
import argparse
import json
import os
from pathlib import Path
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


def discovery_schema(dotnet):
    cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
    calls = [("initialize", {"protocolVersion": "2025-06-18"}), ("tools/list", {})]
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
    schema, = (tool["inputSchema"] for tool in replies[2]["result"]["tools"] if tool["name"] == "scenario.open")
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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--install-dependency", action="store_true", help="Use a temporary pinned jsonschema install")
    args = parser.parse_args()
    dotnet = args.dotnet.resolve()
    if not args.install_dependency:
        validate(discovery_schema(dotnet))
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
