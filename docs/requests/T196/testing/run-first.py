"""Only T196 existing type580 active/cold/online; explicit effective scope required for execution."""
import argparse
import hashlib
import json
import shutil
import sys
import threading
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, "scripts")
from workboard.environment import sdk_executable, stored_environment
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot
from workboard.windows_job import checked, close, open_job, terminate_job

parser = argparse.ArgumentParser()
parser.add_argument("kind", choices=["discover", "test"])
parser.add_argument("--effective", help="T900 forward task/card scope commit, mandatory for native test")
args = parser.parse_args()
root = Path.cwd()
testing = root / "docs/requests/T196/testing"
scope = root / "tests/NEngine.Integration.Tests/NativeFitting/BurstJammers"
producer = "14f47e0039ab96afe0b958cd202274b4b645b55b"
test_pin = "36ba6fd4039ced53e5b3509ca483afe3a93f740f"
build_receipt = testing / "runs/build-natural-one-97851909bd4d40029a6c6f6c21af68fb/result.json"
method = "NEngine.Integration.Tests.NativeFitting.BurstJammers.BurstJammerTests."
method += "Natural_both_public_entries_match_all_roots_bits_AST_and_sources"
name = method + "(type: 580, active: True, hot: False, online: True)"
filter_text = ("FullyQualifiedName=" + method + "&DisplayName~type: 580&DisplayName~active: True"
               "&DisplayName~hot: False&DisplayName~online: True")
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
            for name_part in ["bin", "obj"] if (project / name_part).exists()
            for p in (project / name_part).rglob("*") if p.is_file()}


def binaries():
    directory = root / "tests/NEngine.Integration.Tests/bin/Release/net10.0"
    return {name_part: hashlib.sha256((directory / name_part).read_bytes()).hexdigest()
            for name_part in ["NEngine.Integration.Tests.dll", "NEngine.Integration.Tests.pdb",
                              "NEngine.Admission.dll", "NEngine.Admission.pdb", "NEngine.Core.dll"]}


def task_bytes():
    return sum(p.stat().st_size for p in testing.rglob("*") if p.is_file())


def native_scope():
    assert args.effective, "No effective first1 scope supplied; native execution is held."
    entries = json.loads(git(root, "show", args.effective + ":docs/plan/tasks.json"))["tasks"]
    entry = next(e for e in entries if e["id"] == "T196")
    binding = entry["ao_scope"]
    assert binding["owner"] == "newfitlab-3" and binding["producer_pin"] == producer
    assert Path(binding["author_tree"]).resolve() == root.resolve()
    value = binding["native_scope"]
    assert isinstance(value, str) and "580" in value and "expected1" in value
    assert "not authorized" not in value.casefold() and "prep only" not in value.casefold()
    card = git(root, "show", args.effective + ":" + entry["card"])
    assert "580" in card and "expected1" in card
    assert entry["write"] == ["tests/NEngine.Integration.Tests/NativeFitting/BurstJammers/",
                              "docs/requests/T196/testing/"]
    return {"effective": args.effective, "native_scope": value,
            "card_sha256": hashlib.sha256(card.encode("utf-8")).hexdigest()}


def counters_pass(counts):
    successful = ("total", "executed", "passed")
    zero = ("failed", "notExecuted", "error", "aborted", "timeout", "inconclusive", "passedButRunAborted",
            "notRunnable", "disconnected", "warning", "inProgress", "pending")
    try:
        return (len(counts) == 1 and all(int(counts[0].get(key, "-1")) == 1 for key in successful)
                and all(int(counts[0].get(key, "-1")) == 0 for key in zero))
    except (ValueError, TypeError):
        return False


head = git(root, "rev-parse", "HEAD").strip()
sources = hashes()
binary_before = binaries()
build = json.loads(build_receipt.read_text(encoding="utf-8"))
before = products()
limit, run_guard, reserve = 256 * 1024 * 1024, 64 * 1024 * 1024, 64 * 1024 * 1024
log_receipt_plan = 1024 * 1024  # Planning only; included in measured run outputs, no separate hard cap.
previous_build_bytes = sum(json.loads(p.read_text(encoding="utf-8"))["changed_build_bytes"]
                           for p in testing.glob("**/result.json"))
prior_files = task_bytes()
prior = prior_files + previous_build_bytes
out = testing / "first-runs" / (args.kind + "-" + uuid.uuid4().hex)
runtime = testing / "runtime"
existing_runtime = set(runtime.iterdir()) if runtime.exists() else set()
sdk, version = sdk_executable(root)
environment = stored_environment(root)
environment["NENGINE_CAPTURE_SUCCESS"] = "0"
environment["NENGINE_T196_CAPTURE_BYTES"] = str(run_guard)
command = [str(sdk), "test", "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "--no-restore", "--no-build", "-c", "Release", "-m:1", "-p:UseSharedCompilation=false",
           "-nodeReuse:false", "--filter", filter_text]
if args.kind == "discover":
    command += ["--list-tests"]
else:
    command += ["--logger", "trx", "--results-directory", str(out),
                "--", "xUnit.StopOnFail=true", "xUnit.ParallelizeTestCollections=false"]
receipt = {"execution_head": head, "test_pin": test_pin, "producer_pin": producer,
           "binary_before": binary_before,
           "source_before": sources, "command": command, "sdk_version": version, "expected_names": [name],
           "expected_count": 1, "passed": False, "native_execution": args.kind == "test",
           "prior_task_files_bytes": prior_files, "previous_build_bytes": previous_build_bytes,
           "prior_cumulative_bytes": prior, "budget_bytes": limit, "run_guard_bytes": run_guard,
           "stop_reserve_bytes": reserve, "planned_log_receipt_bytes": log_receipt_plan,
           "planned_total_bytes": prior + run_guard + reserve + log_receipt_plan,
           "capture_quota_scope": "single shared process/run body plus text and markers",
           "guard_is_mathematical_upper_bound": False, "poll_seconds": 0.1,
           "stop_path_exercised": False, "planned_new_store_count": 0}


def measured():
    changed = sum(size for p, (size, stamp) in products().items() if before.get(p) != (size, stamp))
    current_files = task_bytes()
    return current_files + previous_build_bytes + changed, current_files - prior_files + changed, changed


def monitor(slot, stop):
    while not stop.wait(0.1):
        try:
            total, new_bytes, _ = measured()
            receipt["peak_measured_cumulative_bytes"] = max(receipt.get("peak_measured_cumulative_bytes", 0), total)
            receipt["peak_measured_new_bytes"] = max(receipt.get("peak_measured_new_bytes", 0), new_bytes)
            if new_bytes >= run_guard or total >= limit - reserve:
                receipt["stop_reason"] = "sampled_output_guard"
            elif shutil.disk_usage(root).free < 1024 * 1024 * 1024:
                receipt["stop_reason"] = "free_space_guard"
        except Exception as error:
            receipt["stop_reason"] = "monitor_error: " + repr(error)
        if receipt.get("stop_reason") and slot.data.get("job_name"):
            receipt["stop_path_exercised"] = True
            try:
                handle = checked(open_job(8, False, slot.data["job_name"]))
                try:
                    checked(terminate_job(handle, 1))
                finally:
                    close(handle)
            except Exception as error:
                receipt["cancellation_error"] = repr(error)
            return


out.mkdir(parents=True)
try:
    assert build["passed"] and build["execution_head"] == test_pin
    assert all(build["source_after"][p] == digest for p, digest in sources.items()
               if p != Path(__file__).resolve().relative_to(root).as_posix())
    if args.kind == "test":
        receipt["scope_binding"] = native_scope()
        assert not any(p.parent.name.startswith("test-") for p in testing.glob("first-runs/*/result.json")), \
            "This first1 scope has a preserved test attempt; no automatic retry."
    with ValidationSlot(root, "T196-first-" + args.kind, "heavy") as slot:
        assert head == git(root, "rev-parse", "HEAD").strip() and sources == hashes()
        assert binary_before == binaries()
        live_prior = task_bytes() + previous_build_bytes
        assert live_prior + run_guard + reserve + log_receipt_plan < limit, "Cumulative budget does not fit."
        assert shutil.disk_usage(root).free >= 1024 * 1024 * 1024
        receipt["launch_cumulative_bytes"] = live_prior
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
    receipt["binary_after"] = binaries()
    result = receipt["execution"]
    receipt["passed"] = result["exit_code"] == 0 and not result["timed_out"]
    receipt["passed"] &= not receipt.get("stop_reason") and sources == receipt["source_after"]
    receipt["passed"] &= binary_before == receipt["binary_after"]
    if args.kind == "discover":
        names = [line.strip() for line in (out / "output.log").read_text(encoding="utf-8").splitlines()
                 if line.strip().startswith(method)]
        receipt["discovered_names"] = names
        receipt["passed"] &= names == [name]
    else:
        counts, names, errors = [], [], []
        for trx in out.glob("*.trx"):
            try:
                for node in ET.parse(trx).getroot().iter():
                    tag = node.tag.rsplit("}", 1)[-1]
                    if tag == "Counters":
                        counts.append(dict(node.attrib))
                    elif tag == "UnitTestResult":
                        names.append(node.attrib.get("testName", ""))
            except (ET.ParseError, OSError) as error:
                errors.append({"path": str(trx), "error": repr(error)})
        receipt.update(counts=counts, executed_names=names, trx_errors=errors)
        receipt["passed"] &= counters_pass(counts) and names == [name] and not errors
except BaseException as error:
    receipt["error"] = repr(error)
    receipt["cancelled"] = isinstance(error, KeyboardInterrupt)
finally:
    total, new_bytes, changed = measured()
    receipt.update(cumulative_excluding_own_receipt=total, output_bytes=new_bytes, changed_build_bytes=changed)
    created = set(runtime.iterdir()) - existing_runtime if runtime.exists() else set()
    receipt["runtime_outputs"] = {str(p.relative_to(root)): sum(f.stat().st_size for f in p.rglob("*")
                                  if f.is_file()) for p in created}
    receipt["capture_incomplete"] = [str(f.relative_to(root)) for p in created
                                     for f in p.rglob("capture-incomplete.txt")]
    receipt["capture_errors"] = [str(f.relative_to(root)) for p in created for f in p.rglob("capture-error.txt")]
    receipt["passed"] &= new_bytes < run_guard and total < limit
    receipt["partial"] = bool(receipt.get("error") or receipt.get("cancelled") or receipt.get("stop_reason")
                              or receipt.get("execution", {}).get("timed_out") or receipt.get("trx_errors")
                              or receipt["capture_incomplete"] or receipt["capture_errors"] or not receipt["passed"])
    receipt["free_after_bytes"] = shutil.disk_usage(root).free
    try:
        write_json(out / "result.json", receipt)
    except BaseException as error:
        receipt["passed"] = False
        receipt["partial"] = True
        receipt["receipt_write_error"] = repr(error)
    print(json.dumps({"receipt": str(out / "result.json"), **receipt}, ensure_ascii=False), flush=True)
sys.exit(0 if receipt["passed"] else 1)
