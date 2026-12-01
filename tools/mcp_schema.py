"""Shared MCP stdio and JSON Schema validation helpers."""
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]


def run_with_jsonschema(script, *args):
    # Keep runner Python unchanged and let the child release native modules before Windows removes the directory.
    with TemporaryDirectory(prefix="scenario-open-schema-") as target:
        subprocess.run([sys.executable, "-B", "-m", "pip", "install", "--disable-pip-version-check",
                        "--no-cache-dir", "--no-compile", "--only-binary=:all:", "--target", target,
                        "jsonschema==4.25.1"], check=True)
        return subprocess.run([sys.executable, "-B", str(script), *args],
                              env=dict(os.environ, PYTHONPATH=target)).returncode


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
