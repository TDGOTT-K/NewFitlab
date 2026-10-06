"""T196 preparation only: bounded build or nonexecuting discovery, never native tests."""
import argparse
import hashlib
import json
import re
import shutil
import sys
import threading
import uuid
from pathlib import Path

sys.path.insert(0, "scripts")
from workboard.environment import sdk_executable, stored_environment
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot
from workboard.windows_job import checked, close, open_job, terminate_job

parser = argparse.ArgumentParser()
parser.add_argument("kind", choices=["build", "discover"])
parser.add_argument("--group", choices=["natural", "boundary", "host", "natural-one"], default="natural-one")
args = parser.parse_args()
root = Path.cwd()
testing = root / "docs/requests/T196/testing"
scope = root / "tests/NEngine.Integration.Tests/NativeFitting/BurstJammers"
producer = "14f47e0039ab96afe0b958cd202274b4b645b55b"
paths = list(scope.glob("*.cs")) + [
    root / "src/NEngine.Admission/NativeFitting/Effects" / path for path in [
        "BurstJammers/EveOrdinaryBurstJammers.cs", "Application/EveOrdinaryEffectApplication.cs",
        "Application/EveOrdinaryEffectDispatch.cs"]]
paths += [root / "docs/specs/native-ordinary-burst-jammer-sources.md", Path(__file__).resolve()]


def hashes():
    return {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in paths}


def products():
    return {p: (p.stat().st_size, p.stat().st_mtime_ns)
            for base in [root / "src", root / "tests"] for project in base.iterdir() if project.is_dir()
            for name in ["bin", "obj"] if (project / name).exists()
            for p in (project / name).rglob("*") if p.is_file()}


prefix = "NEngine.Integration.Tests.NativeFitting.BurstJammers."
groups = {"natural": (prefix + "BurstJammerTests", 50),
          "boundary": (prefix + "BurstJammerBoundaryTests", 66),
          "host": (prefix + "BurstJammerHostTests", 14)}
if args.group == "natural-one":
    method = prefix + "BurstJammerTests.Natural_both_public_entries_match_all_roots_bits_AST_and_sources"
    filter_text = ("FullyQualifiedName=" + method + "&DisplayName~type: 580&DisplayName~active: True"
                   "&DisplayName~hot: False&DisplayName~online: True")
    expected = 1
else:
    class_name, expected = groups[args.group]
    filter_text = "FullyQualifiedName~" + class_name + "."

head = git(root, "rev-parse", "HEAD").strip()
sources = hashes()
sdk, version = sdk_executable(root)
environment = stored_environment(root)
environment["NENGINE_CAPTURE_SUCCESS"] = "0"
environment["NENGINE_T196_CAPTURE_BYTES"] = str(64 * 1024 * 1024)
before = products()
limit = 256 * 1024 * 1024
guard = 16 * 1024 * 1024  # Incremental preparation output guard; cumulative ledger remains unchanged.
reserve = 64 * 1024 * 1024
out = testing / "runs" / (args.kind + "-" + args.group + "-" + uuid.uuid4().hex)
# Only this task's small preparation output is measured; no historical runtime/fullstore traversal.
prior = sum(p.stat().st_size for p in testing.rglob("*") if p.is_file())
previous_build_bytes = sum(json.loads(p.read_text(encoding="utf-8"))["changed_build_bytes"]
                           for p in (testing / "runs").glob("*/result.json"))
prior += previous_build_bytes


def sizes():
    task_bytes = sum(p.stat().st_size for p in testing.rglob("*") if p.is_file())
    built = sum(size for p, (size, stamp) in products().items() if before.get(p) != (size, stamp))
    return task_bytes, built


def monitor(slot, stop):
    while not stop.wait(0.1):
        try:
            task_bytes, built = sizes()
            measured = task_bytes + built + previous_build_bytes
            receipt["peak_measured_bytes"] = max(receipt.get("peak_measured_bytes", 0), measured)
            if measured - prior >= guard:
                receipt["stop_reason"] = "sampled_output_guard"
            elif shutil.disk_usage(root).free < 1024 * 1024 * 1024:
                receipt["stop_reason"] = "free_space_guard"
        except Exception as error:
            receipt["stop_reason"] = "monitor_error: " + repr(error)
        if receipt.get("stop_reason") and slot.data.get("job_name"):
            try:
                handle = checked(open_job(8, False, slot.data["job_name"]))
                try:
                    checked(terminate_job(handle, 1))
                finally:
                    close(handle)
            except Exception as error:
                receipt["cancellation_error"] = repr(error)
            return


command = [str(sdk), "build" if args.kind == "build" else "test",
           "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "--no-restore", "-c", "Release", "-m:1", "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.kind == "discover":
    command += ["--no-build", "--list-tests", "--filter", filter_text]
receipt = {"execution_head": head, "producer_pin": producer, "source_before": sources,
           "command": command, "sdk_version": version, "native_execution": False,
           "passed": False, "expected_discovery": expected if args.kind == "discover" else None,
           "prior_task_bytes": prior, "budget_bytes": limit, "sampled_guard_bytes": guard,
           "previous_build_bytes": previous_build_bytes,
           "stop_reserve_bytes": reserve, "poll_seconds": 0.1,
           "guard_is_mathematical_upper_bound": False, "cancellation_exercised": False}
out.mkdir(parents=True)
try:
    with ValidationSlot(root, "T196-prepare-" + args.kind, "heavy") as slot:
        assert head == git(root, "rev-parse", "HEAD").strip()
        assert sources == hashes()
        assert prior + guard + reserve < limit, "Preparation ledger cannot fit reserved output."
        assert shutil.disk_usage(root).free >= 1024 * 1024 * 1024
        receipt["launch_free_bytes"] = shutil.disk_usage(root).free
        receipt["slot"] = str(slot.path)
        stop = threading.Event()
        watcher = threading.Thread(target=monitor, args=(slot, stop))
        watcher.start()
        try:
            receipt["execution"] = execute(command, root, out / "output.log", 120,
                                           environment=environment, slot=slot)
        finally:
            stop.set()
            watcher.join()
    receipt["source_after"] = hashes()
    result = receipt["execution"]
    receipt["passed"] = result["exit_code"] == 0 and not result["timed_out"]
    receipt["passed"] &= not receipt.get("stop_reason") and sources == receipt["source_after"]
    log = (out / "output.log").read_text(encoding="utf-8", errors="strict")
    if args.kind == "discover":
        names = [line.strip() for line in log.splitlines() if line.strip().startswith(prefix)]
        receipt["discovered_names"] = names
        receipt["passed"] &= len(names) == expected and len(set(names)) == expected
    else:
        receipt["warning_error_summaries"] = re.findall(
            r"^\s*(\d+)\s+(?:Warning\(s\)|Error\(s\)|个警告|个错误)\s*$", log, re.MULTILINE)
        receipt["passed"] &= receipt["warning_error_summaries"] == ["0", "0"]
except BaseException as error:
    receipt["error"] = repr(error)
    receipt["cancelled"] = isinstance(error, KeyboardInterrupt)
finally:
    receipt["task_output_bytes"], receipt["changed_build_bytes"] = sizes()
    receipt["measured_bytes_excluding_own_receipt"] = (receipt["task_output_bytes"]
                                                     + receipt["changed_build_bytes"] + previous_build_bytes)
    receipt["passed"] &= receipt["measured_bytes_excluding_own_receipt"] - prior < guard
    receipt["partial"] = bool(receipt.get("stop_reason") or receipt.get("error")
                              or receipt.get("execution", {}).get("timed_out"))
    receipt["free_after_bytes"] = shutil.disk_usage(root).free
    try:
        write_json(out / "result.json", receipt)
    except BaseException as error:
        receipt["passed"] = False
        receipt["partial"] = True
        receipt["receipt_write_error"] = repr(error)
    print(json.dumps({"receipt": str(out / "result.json"), **receipt}, ensure_ascii=False), flush=True)
sys.exit(0 if receipt["passed"] else 1)
