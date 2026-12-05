"""Shared MCP stdio and JSON Schema validation helpers."""
from decimal import Decimal
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess
import sys
import sysconfig
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]
SCHEMA_LOCK = Path(__file__).with_name("mcp-schema-requirements.txt")
SCHEMA_TARGET = "cpython-310-win-amd64"


def schema_pip(command, *args):
    subprocess.run([sys.executable, "-B", "-m", "pip", command, "--disable-pip-version-check",
                    "--no-cache-dir", "--only-binary=:all:", "--require-hashes",
                    "-r", str(SCHEMA_LOCK), *args], check=True)


def schema_wheels(cache):
    wheelhouse = cache / SCHEMA_TARGET / sha256(SCHEMA_LOCK.read_bytes()).hexdigest()
    if not wheelhouse.is_dir():
        wheelhouse.parent.mkdir(parents=True, exist_ok=True)
        # Publish only a complete, hash-checked download; interrupted restores never become cache hits.
        with TemporaryDirectory(prefix="restore-", dir=wheelhouse.parent) as staging:
            wheels = Path(staging) / "wheels"
            schema_pip("download", "--dest", str(wheels))
            try:
                wheels.rename(wheelhouse)
            except FileExistsError:
                # Another Windows restore won the race. The install verifies its wheels below.
                if not wheelhouse.is_dir():
                    raise
    return wheelhouse


def run_with_jsonschema(script, *args):
    if f"{sys.implementation.cache_tag}-{sysconfig.get_platform()}" != SCHEMA_TARGET:
        raise SystemExit("The locked MCP schema checker requires Windows x64 CPython 3.10.")

    # Keep runner Python unchanged and let the child release native modules before Windows removes the directory.
    with TemporaryDirectory(prefix="scenario-open-schema-") as scratch:
        runner_cache = os.environ.get("RUNNER_TOOL_CACHE")
        cache = Path(runner_cache) / "newfitlab/mcp-schema-wheels" if runner_cache else Path(scratch)
        wheels = schema_wheels(cache)
        target = str(Path(scratch) / "site")
        schema_pip("install", "--no-index", "--find-links", str(wheels), "--ignore-installed",
                   "--no-compile", "--target", target)
        return subprocess.run([sys.executable, "-B", str(script), *args],
                              env=dict(os.environ, PYTHONPATH=target)).returncode


def encode_request(value):
    """Encode JSON-shaped RPC data without coercing Decimal to float or string."""
    if isinstance(value, Decimal):
        if not value.is_finite():
            raise ValueError("Non-finite Decimal is not a JSON number")
        return str(value)
    if isinstance(value, dict):
        return "{" + ", ".join(json.dumps(key) + ": " + encode_request(item) for key, item in value.items()) + "}"
    if isinstance(value, (list, tuple)):
        return "[" + ", ".join(map(encode_request, value)) + "]"
    return json.dumps(value, allow_nan=False)


def stdio(dotnet, *calls, parse_float=float):
    cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
    calls = (("initialize", {"protocolVersion": "2025-06-18"}), *calls)
    requests = "".join(encode_request({"jsonrpc": "2.0", "id": i, "method": method, "params": params}) + "\n"
                       for i, (method, params) in enumerate(calls, start=1))
    run = subprocess.run([str(dotnet), str(cli), "mcp", "--stdio"], cwd=ROOT,
                         env=dict(os.environ, DOTNET_ROOT=str(dotnet.parent)), input=requests,
                         capture_output=True, encoding="utf-8", timeout=30)
    if run.returncode:
        raise SystemExit(f"MCP CLI exited {run.returncode}: {run.stderr or run.stdout}")
    replies = {reply["id"]: reply for reply in
               (json.loads(line, parse_float=parse_float) for line in run.stdout.splitlines())}
    for request_id, (method, _) in enumerate(calls, start=1):
        if "result" not in replies.get(request_id, {}):
            raise SystemExit(f"MCP {method} failed: {replies.get(request_id, run.stderr)}")
    return [replies[i]["result"] for i in range(2, len(calls) + 1)]


def discovery_schema(dotnet):
    listed, = stdio(dotnet, ("tools/list", {}), parse_float=Decimal)
    schema, = (tool["inputSchema"] for tool in listed["tools"] if tool["name"] == "scenario.open")
    return schema


def validation_errors(schema, samples):
    from jsonschema import Draft202012Validator, validators

    types = Draft202012Validator.TYPE_CHECKER

    def is_integer(checker, value):
        # JSON Schema treats numbers with zero fractional part as integers, regardless of spelling.
        if isinstance(value, Decimal):
            return value.is_finite() and value == value.to_integral_value()
        return types.is_type(value, "integer")

    Draft202012Validator.check_schema(schema)
    validator = validators.extend(Draft202012Validator, type_checker=types.redefine("integer", is_integer))(schema)
    return [(fixture, error.json_path, error.message)
            for fixture, request in samples
            for error in validator.iter_errors(request)]
