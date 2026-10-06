"""Bounded helper validation; no snapshots, input copies, or historical suite reruns."""
import argparse
import hashlib
import json
import shutil
import sys
import threading
import uuid
from pathlib import Path

sys.path.insert(0, "scripts")
from workboard.environment import sdk_executable, stored_environment
from workboard.evidence import trx_counts
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot
from workboard.windows_job import checked, close, open_job, terminate_job

parser = argparse.ArgumentParser()
parser.add_argument("kind", choices=["build", "test"])
args = parser.parse_args()
root = Path.cwd()
sdk, version = sdk_executable(root)
environment = stored_environment(root)
environment["NENGINE_CAPTURE_SUCCESS"] = "0"
head = git(root, "rev-parse", "HEAD").strip()
scope = root / "tests/NEngine.Integration.Tests/NativeFitting/CloakingSkill"
sources = {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
           for p in scope.glob("*.cs")}
testing = root / "docs/requests/T179/testing"
out = testing / "recorder-runs" / (args.kind + "-" + uuid.uuid4().hex)
parents = [testing / "observations", testing / "recorder-controls"]
existing = {p for parent in parents if parent.exists() for p in parent.iterdir()}


def products():
    return {p: (p.stat().st_size, p.stat().st_mtime_ns)
            for base in [root / "src", root / "tests"] for project in base.iterdir() if project.is_dir()
            for name in ["bin", "obj"] if (project / name).exists()
            for p in (project / name).rglob("*") if p.is_file()}


before = products()
limit = 256 * 1024 * 1024
reserve = 64 * 1024 * 1024
prior = sum(json.loads(p.read_text(encoding="utf-8"))["output_bytes"] + p.stat().st_size
            for p in (testing / "recorder-runs").glob("*/result.json"))


def output_sizes():
    created = [p for parent in parents if parent.exists() for p in parent.iterdir() if p not in existing]
    outputs = {str(p.relative_to(root)): sum(f.stat().st_size for f in p.rglob("*") if f.is_file())
               for p in created}
    built = sum(size for p, (size, stamp) in products().items() if before.get(p) != (size, stamp))
    logs = sum(p.stat().st_size for p in out.rglob("*") if p.is_file())
    return outputs, built, logs


def watch_budget(slot, stop):
    while not stop.wait(0.1):
        try:
            outputs, built, logs = output_sizes()
            total = prior + sum(outputs.values()) + built + logs
            receipt["peak_measured_cumulative_bytes"] = max(receipt.get("peak_measured_cumulative_bytes", 0), total)
            if total >= limit - reserve:
                receipt["stop_reason"] = "output_budget_guard"
            elif shutil.disk_usage(root).free < 1024 * 1024 * 1024:
                receipt["stop_reason"] = "free_space_guard"
        except Exception as error:
            receipt["stop_reason"] = "budget_monitor_error: " + str(error)
        if receipt.get("stop_reason") and slot.data.get("job_name"):
            try:
                handle = checked(open_job(8, False, slot.data["job_name"]))
                try:
                    checked(terminate_job(handle, 1))
                finally:
                    close(handle)
            except Exception as error:
                receipt["budget_cancellation_error"] = str(error)
            return


out.mkdir(parents=True)
command = [str(sdk), args.kind, "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "--no-restore", "-c", "Release", "-m:1", "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.kind == "test":
    command += ["--no-build", "--filter",
                "FullyQualifiedName~CloakingSkillTests.Natural_public_full_fitting_matches_all_roots_edges_sources"
                "|FullyQualifiedName~CloakingSkillRecorderTests.Minimal_admitted_control",
                "--logger", "trx", "--results-directory", str(out)]
receipt = {"head": head, "sdk_version": version, "command": command, "source_before": sources,
           "free_before": shutil.disk_usage(root).free, "capture_success": False, "passed": False,
           "prior_output_bytes": prior, "budget_bytes": limit, "stop_reserve_bytes": reserve}
try:
    with ValidationSlot(root, "T179-recorder-" + args.kind, "heavy") as slot:
        assert head == git(root, "rev-parse", "HEAD").strip()
        assert shutil.disk_usage(root).free > 1024 * 1024 * 1024
        assert prior < limit - reserve
        receipt["slot"] = str(slot.path)
        receipt["launch_free"] = shutil.disk_usage(root).free
        stop = threading.Event()
        watcher = threading.Thread(target=watch_budget, args=(slot, stop))
        watcher.start()
        try:
            receipt["execution"] = execute(command, root, out / "output.log", 120,
                                           environment=environment, slot=slot)
        finally:
            stop.set()
            watcher.join()
    receipt["source_after"] = {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
                               for p in scope.glob("*.cs")}
    result = receipt["execution"]
    receipt["passed"] = result["exit_code"] == 0 and not result["timed_out"]
    receipt["passed"] &= not receipt.get("stop_reason")
    receipt["passed"] &= sources == receipt["source_after"]
    if args.kind == "test":
        counts, projects = trx_counts(out)
        receipt["counts"] = counts
        receipt["passed"] &= (projects > 0 and counts["total"] == counts["passed"] == 4
                              and counts["failed"] == counts["notExecuted"] == 0)
except BaseException as error:
    receipt["error"] = str(error)
    receipt["cancelled"] = isinstance(error, KeyboardInterrupt)
    raise
finally:
    receipt["new_outputs"], receipt["changed_build_bytes"], receipt["log_trx_bytes"] = output_sizes()
    receipt["output_bytes"] = (sum(receipt["new_outputs"].values()) + receipt["changed_build_bytes"]
                               + receipt["log_trx_bytes"])
    receipt["cumulative_output_bytes"] = prior + receipt["output_bytes"]
    receipt["passed"] &= receipt["cumulative_output_bytes"] < limit
    receipt["free_after"] = shutil.disk_usage(root).free
    write_json(out / "result.json", receipt)
    print(json.dumps({"receipt": str(out / "result.json"), **receipt}, ensure_ascii=False), flush=True)
sys.exit(0 if receipt["passed"] else 1)
