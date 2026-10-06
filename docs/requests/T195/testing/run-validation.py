"""Bounded exploration source validation using the existing isolated tree and shared prepared dependencies."""
import argparse
import hashlib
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
MAIN = Path("D:/AI/Workspaces/NewFitlab")
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.environment import checkout_environment, sdk_executable
from workboard.resources import ValidationSlot
from workboard.windows_job import WindowsJob, checked, exit_code, w

LIMIT = 256 * 1024 * 1024
GUARD = 192 * 1024 * 1024
FREE_RESERVE = 1024 * 1024 * 1024
RUNTIME = ROOT / "docs/requests/T195/testing/runtime"


def inventory():
    bases = [RUNTIME]
    bases += [project / name for area in (ROOT / "src", ROOT / "tests")
              for project in area.iterdir() if project.is_dir() for name in ("bin", "obj")]
    return {p: (p.stat().st_size, p.stat().st_mtime_ns)
            for base in bases if base.exists() for p in base.rglob("*") if p.is_file()}


def output_bytes(baseline, run):
    changed = sum(size for path, (size, stamp) in inventory().items()
                  if baseline.get(path) != (size, stamp))
    return changed + sum(p.stat().st_size for p in run.rglob("*") if p.is_file())


def source_hashes():
    paths = list((ROOT / "tests/NEngine.Integration.Tests/NativeFitting/Exploration").glob("*.cs"))
    paths += list((ROOT / "src").rglob("*.cs"))
    return {str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in paths if "bin" not in p.parts and "obj" not in p.parts}


def bounded(command, run, environment, slot, baseline):
    started = time.monotonic()
    job = WindowsJob()
    reason = None
    failure = None
    code = None
    peak = 0
    try:
        with (run / "command.log").open("wb") as stream:
            slot.tree(job.name)
            job.start(command, ROOT, stream, {**os.environ, **environment})
            slot.child(job.pid)
            while True:
                try:
                    code = job.wait(0.1)
                    break
                except subprocess.TimeoutExpired:
                    peak = max(peak, output_bytes(baseline, run))
                    if peak >= GUARD:
                        reason = "output_budget_guard"
                    elif shutil.disk_usage(ROOT).free < FREE_RESERVE:
                        reason = "free_space_guard"
                    elif time.monotonic() - started >= 120:
                        reason = "timeout"
                    if reason:
                        job.terminate()
                        actual = w.DWORD()
                        checked(exit_code(job.process, actual))
                        code = actual.value
                        break
    except BaseException as error:
        failure = {"type": type(error).__name__, "message": str(error)}
        reason = "supervisor_interrupted"
        job.terminate()
        if job.started:
            actual = w.DWORD()
            checked(exit_code(job.process, actual))
            code = actual.value
    finally:
        job.close()
    return {"exit_code": code, "timed_out": reason == "timeout", "cancel_reason": reason,
            "error": failure, "seconds": round(time.monotonic() - started, 3),
            "peak_measured_bytes": peak, "executable": getattr(job, "executable", None)}


def counts_pass(counts, expected=12):
    success = ("total", "executed", "passed")
    zero = ("failed", "notExecuted", "error", "aborted", "timeout", "inconclusive", "passedButRunAborted",
            "notRunnable", "disconnected", "warning", "inProgress", "pending")
    try:
        return (bool(counts) and all(sum(int(c[key]) for c in counts) == expected for key in success)
                and all(int(c[key]) >= 0 for c in counts for key in success)
                and all(int(c[key]) == 0 for c in counts for key in zero))
    except (KeyError, ValueError, TypeError):
        return False

parser = argparse.ArgumentParser()
parser.add_argument("action", choices=("restore", "build", "test"))
parser.add_argument("--head", required=True)
parser.add_argument("--filter")
parser.add_argument("--recording-control", action="store_true")
args = parser.parse_args()
expected_count = 2 if args.recording_control else 12
if args.recording_control:
    assert args.action == "test", "Recording control is a no-build serialization check only"
    LIMIT = 1024 * 1024
    GUARD = 768 * 1024
head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
assert head == args.head, "Tester checkout changed"
assert not subprocess.check_output(["git", "diff", "50418f602441f444a08030226c7131b9ed9efcd0",
                                   "--", "src"], cwd=ROOT), "Fixed producer source differs"
if args.action == "test":
    permitted = ("FullyQualifiedName~Exploration.ExplorationRecordingTests" if args.recording_control
                 else "FullyQualifiedName~Exploration.ExplorationHostTests")
    assert args.filter == permitted, "Only specifically authorized Host12 or nonengine recording control"
sdk, version = sdk_executable(ROOT)
environment = checkout_environment(ROOT, sdk)
environment.update(NUGET_PACKAGES=str(MAIN / ".tools/nuget-packages"),
                   NUGET_HTTP_CACHE_PATH=str(MAIN / ".tools/nuget-http"))
oracle = MAIN / "oracle/raw/bin"
for name, expected in (("NEngine.Core.dll", "6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f"),
                       ("NEngine.Core.pdb", "e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852")):
    assert hashlib.sha256((oracle / name).read_bytes()).hexdigest() == expected
run = ROOT / "artifacts/T195" / (args.action + "-" + uuid.uuid4().hex)
run.mkdir(parents=True)
command = [str(sdk), args.action, "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "-p:NEngineOracleDir=" + str(oracle), "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.action == "restore":
    command += ["--locked-mode", "--disable-parallel", "--packages", environment["NUGET_PACKAGES"]]
else:
    command += ["-c", "Release", "-m:1", "--no-restore", "--nologo", "-v:minimal"]
if args.action == "test":
    command += ["--no-build", "--filter", args.filter, "--logger", "trx",
                "--results-directory", str(run / "trx")]
sources_before = source_hashes()
with ValidationSlot(ROOT, "T195-" + args.action, "heavy") as slot:
    assert head == subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    free_before = shutil.disk_usage(ROOT).free
    assert free_before >= FREE_RESERVE + LIMIT, "Insufficient stop/failure/receipt reserve"
    baseline = inventory()
    result = bounded(command, run, environment, slot, baseline)
result.update(actual_head=head, head_after=subprocess.check_output(
    ["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(), command=command, root=str(ROOT),
    sdk_version=version, free_before=free_before, free_after=shutil.disk_usage(ROOT).free, slot=str(slot.path),
    source_before=sources_before, source_after=source_hashes(),
    expected_count=expected_count if args.action == "test" else None,
    budget_bytes=LIMIT, guard_bytes=GUARD, stop_reserve_bytes=LIMIT-GUARD,
    output_bytes_before_receipt=output_bytes(baseline, run))
# Save actual Job outcome before parsing potentially interrupted TRX; retain original empty Host files.
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
counts = []
errors = []
if args.action == "test":
    for trx in (run / "trx").glob("*.trx"):
        try:
            counter = ET.parse(trx).find(".//{*}Counters")
            if counter is None:
                raise ValueError("Counters missing")
            counts.append(dict(counter.attrib))
        except (ET.ParseError, ValueError, OSError) as error:
            errors.append({"path": str(trx), "error": str(error)})
count_ok = args.action != "test" or counts_pass(counts, expected_count)
result.update(counts=counts, trx_errors=errors, count_ok=count_ok)
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
result["output_bytes"] = output_bytes(baseline, run)
result["passed"] = (result["exit_code"] == 0 and not result["timed_out"] and not result["cancel_reason"]
                    and count_ok and not errors and result["head_after"] == head
                    and result["source_before"] == result["source_after"] and result["output_bytes"] < LIMIT)
result["evidence_may_be_incomplete"] = bool(result["cancel_reason"] or errors)
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
summary = {key: value for key, value in result.items() if key not in ("source_before", "source_after", "command")}
print(json.dumps({"run": str(run), "result": summary}, indent=2), flush=True)
print((run / "command.log").read_text(encoding="utf-8", errors="replace")[-6000:])
sys.exit(0 if result["passed"] else 1)
