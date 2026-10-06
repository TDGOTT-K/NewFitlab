"""Bounded T191 validation in the existing prepared author and shared heavy queue."""
import argparse
import json
import os
import shutil
import subprocess
import sys
import time
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.environment import checkout_environment, sdk_executable
from workboard.processes import execute
from workboard.resources import ValidationSlot
from workboard.windows_job import WindowsJob, checked, exit_code, w

parser = argparse.ArgumentParser()
parser.add_argument("action", choices=("build", "test"))
parser.add_argument("--head", required=True)
parser.add_argument("--filter")
parser.add_argument("--expected-count", type=int)
parser.add_argument("--capture-success", action="store_true")
parser.add_argument("--fixture-cases", type=int)
parser.add_argument("--prior-output-bytes", type=int, default=0)
parser.add_argument("--readonly-store-root")
args = parser.parse_args()
LIMIT = 256 * 1024 * 1024
RUNTIME = ROOT / "docs/requests/T191/testing/runtime"

def size(path):
    return sum(p.stat().st_size for p in path.rglob("*") if p.is_file()) if path.exists() else 0

def bounded(command, run, environment, slot, baseline):
    started = time.monotonic()
    tree = WindowsJob()
    reason = None
    failure = None
    code = None
    try:
        with (run / "command.log").open("wb") as stream:
            slot.tree(tree.name)
            tree.start(command, ROOT, stream, {**os.environ, **environment})
            slot.child(tree.pid)
            while True:
                try:
                    code = tree.wait(0.2)
                    break
                except subprocess.TimeoutExpired:
                    written = args.prior_output_bytes + size(RUNTIME) - baseline + size(run)
                    if (run / "budget-exceeded.txt").exists():
                        reason = "fixture_prewrite_budget"
                    elif written >= LIMIT - 64 * 1024 * 1024 or size(run) >= 32 * 1024 * 1024:
                        reason = "output_budget_safety_margin"
                    elif time.monotonic() - started >= 120:
                        reason = "timeout"
                    if reason:
                        tree.terminate()
                        actual = w.DWORD()
                        checked(exit_code(tree.process, actual))
                        code = actual.value
                        break
    except BaseException as error:
        failure = {"type": type(error).__name__, "message": str(error)}
        reason = "supervisor_interrupted"
        tree.terminate()
        if tree.started:
            actual = w.DWORD()
            checked(exit_code(tree.process, actual))
            code = actual.value
    finally:
        tree.close()
    return {"exit_code": code, "timed_out": reason == "timeout", "cancel_reason": reason, "error": failure,
            "seconds": round(time.monotonic() - started, 3), "executable": getattr(tree, "executable", None)}

def head():
    return subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()

def counters_pass(counts, expected):
    successful = ("total", "executed", "passed")
    zero = ("failed", "notExecuted", "error", "aborted", "timeout", "inconclusive", "passedButRunAborted",
            "notRunnable", "disconnected", "warning", "inProgress", "pending")
    if not counts:
        return False
    try:
        return (all(sum(int(c.get(key, "-1")) for c in counts) == expected for key in successful)
                and all(int(c.get(key, "-1")) >= 0 for c in counts for key in successful)
                and all(int(c.get(key, "-1")) == 0 for c in counts for key in zero))
    except (ValueError, TypeError):
        return False

assert head() == args.head
assert 0 <= args.prior_output_bytes < LIMIT - 64 * 1024 * 1024
if args.action == "test":
    assert args.filter and args.filter.strip()
    assert args.expected_count and 1 <= args.expected_count <= 12
    assert args.fixture_cases == args.expected_count
sdk, version = sdk_executable(ROOT)
environment = checkout_environment(ROOT, sdk)
environment["NENGINE_CAPTURE_SUCCESS"] = "1" if args.capture_success else "0"
environment["T191_READONLY_STORE_ROOT"] = args.readonly_store_root or ""
run = ROOT / "artifacts/T191" / (args.action + "-" + uuid.uuid4().hex)
run.mkdir(parents=True)
environment["T191_OUTPUT_LIMIT"] = str(128 * 1024 * 1024)
environment["T191_BUDGET_SIGNAL"] = str(run / "budget-exceeded.txt")
command = [str(sdk), args.action, "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "-c", "Release", "-m:1", "--no-restore", "--nologo", "-v:minimal",
           "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.action == "test":
    command += ["--no-build", "--filter", args.filter, "--logger", "trx",
                "--results-directory", str(run / "trx")]
with ValidationSlot(ROOT, "T191-" + args.action, "heavy") as slot:
    assert head() == args.head
    free_before = shutil.disk_usage(ROOT).free
    assert free_before >= LIMIT + 1024 * 1024 * 1024
    baseline = size(RUNTIME)
    print(json.dumps({"running": True, "head": args.head, "slot": str(slot.path),
                      "run": str(run), "command": command}), flush=True)
    result = (bounded(command, run, environment, slot, baseline) if args.action == "test" else
              execute(command, ROOT, run / "command.log", 120, environment=environment, slot=slot))
counts = []
# Persist actual command/Job outcome first: interrupted TRX is evidence, not a reason to lose the receipt.
result.update(actual_head=args.head, head_after=head(), command=command, root=str(ROOT),
              sdk_version=version, free_before=free_before, free_after=shutil.disk_usage(ROOT).free,
              slot=str(slot.path), expected_count=args.expected_count, counts=counts,
              fixture_cases=args.fixture_cases, fixture_limit_bytes=128 * 1024 * 1024,
              readonly_store_root=args.readonly_store_root,
              capture_success=args.capture_success, output_limit_bytes=LIMIT,
              prior_output_bytes=args.prior_output_bytes,
              runtime_new_bytes=size(RUNTIME) - baseline, run_bytes_before_receipt=size(run))
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
trx_errors = []
for trx in (run / "trx").glob("*.trx"):
    try:
        counters = ET.parse(trx).find(".//{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}Counters")
        if counters is None:
            trx_errors.append({"path": str(trx), "error": "Counters missing"})
        else:
            counts.append(dict(counters.attrib))
    except ET.ParseError as error:
        trx_errors.append({"path": str(trx), "error": str(error)})
count_ok = args.action == "build" or counters_pass(counts, args.expected_count)
result.update(counts=counts, trx_errors=trx_errors, count_ok=count_ok)
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"run": str(run), "result": result}, indent=2), flush=True)
print((run / "command.log").read_text(encoding="utf-8", errors="replace")[-10000:])
sys.exit(0 if result["exit_code"] == 0 and not result["timed_out"] and count_ok
         and not result.get("cancel_reason") and not trx_errors
         and head() == args.head
         and args.prior_output_bytes + result["runtime_new_bytes"] + size(run) <= LIMIT else 1)
