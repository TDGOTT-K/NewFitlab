"""Disjoint Natural4+4 and first Host4; prior capacity cases and remaining Host12 cannot be selected."""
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
parser.add_argument("kind", choices=["build", "list", "test"])
parser.add_argument("--group", choices=["natural-a", "natural-b", "host-first", "affected-default"], required=True)
args = parser.parse_args()
root = Path.cwd()
sdk, version = sdk_executable(root)
environment = stored_environment(root)
environment["NENGINE_CAPTURE_SUCCESS"] = "0"
run_guard = (56 if args.group == "natural-b" else 64) * 1024 * 1024
if args.group == "affected-default":
    environment["NENGINE_T197_FAILURE_LIMIT_BYTES"] = str(run_guard)
elif args.group == "natural-b":
    environment["NENGINE_T197_RUN_FAILURE_LIMIT_BYTES"] = str(run_guard)
head = git(root, "rev-parse", "HEAD").strip()
scope = root / "tests/NEngine.Integration.Tests/NativeFitting/Nullifiers"
producer_paths = ["Effects/Application/EveOrdinaryEffectApplication.cs",
                  "Effects/Application/EveOrdinaryEffectDispatch.cs",
                  "Effects/Declarative/EveDeclarativeEffectModels.cs",
                  "Effects/Nullifiers/EveOrdinaryNullifier.cs"]
source_paths = (list(scope.glob("*.cs"))
                + [root / "src/NEngine.Admission/NativeFitting" / p for p in producer_paths]
                + [root / "docs/specs/native-ordinary-nullifier.md"])


def source_hashes():
    return {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in source_paths}


sources = source_hashes()
testing = root / "docs/requests/T197/testing"
batch = testing / "next-batch-runs"
out = batch / (args.kind + "-" + args.group + "-" + uuid.uuid4().hex)
parents = [testing / "runtime"]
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
            for directory in [testing / "capacity-runs", batch]
            for p in directory.glob("*/result.json"))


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
            elif (args.kind == "test" and args.group in {"affected-default", "natural-b"}
                  and total - prior >= run_guard):
                receipt["stop_reason"] = "run_output_guard"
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


prefix = "NEngine.Integration.Tests.NativeFitting.Nullifiers."
natural_class = prefix + "NullifierTests."
natural_method = natural_class + "Natural_entries_preserve_all_roots_bits_AST_and_exact_trusted_edge"
host_class = prefix + "NullifierHostTests."
all_names = {
    "remaining-natural": [
        natural_method + f"(type: {type_id}, active: {active})"
        for type_id, active in [(58919, False), (58972, False), (58972, True)]
    ] + [
        natural_class + "Inactive_omitted_public_root_and_explicit_default_policy_are_separate"
        + f"(type: {type_id})" for type_id in [58919, 58972]
    ] + [
        natural_class + name for name in [
            "Generic_declarative_ID_and_penalty_do_not_replace_trusted_nullifier_edge",
            "Missing_declaration_retains_generic_requires_adapter_rejection",
            "One_changed_bit_and_missing_nullifier_edge_are_hard_comparison_failures",
        ]
    ],
    "host": [
        host_class + "Real_skill_or_hull_rejection_retains_noPlan_and_public_order"
        + f"(skill: {skill}, explain: {explain})"
        for skill in [False, True] for explain in [False, True]
    ] + [
        host_class + "Invalid_metadata_is_rejected_before_graph_or_evaluation"
        + f"(type: {type_id}, explain: {explain})"
        for type_id in [58919, 58972] for explain in [False, True]
    ] + [
        host_class + "Default_scope6_both_modes_preserve_all_roots"
        + f"(type: {type_id}, active: {active}, explain: {explain})"
        for type_id in [58919, 58972] for active in [False, True] for explain in [False, True]
    ],
}
inactive = natural_class + "Inactive_omitted_public_root_and_explicit_default_policy_are_separate"
host_success = host_class + "Default_scope6_both_modes_preserve_all_roots"
host_refusal = host_class + "Invalid_metadata_is_rejected_before_graph_or_evaluation"
filters = {
    "affected-default": "FullyQualifiedName=" + inactive + "&DisplayName~type: 58919",
    "natural-a": ("(FullyQualifiedName=" + natural_method
                  + "&(DisplayName!~type: 58919|DisplayName!~active: True))"
                  + "|(FullyQualifiedName=" + inactive + "&DisplayName~type: 58919)"),
    "natural-b": ("(FullyQualifiedName=" + inactive + "&DisplayName~type: 58972)|"
                  + "|".join("FullyQualifiedName=" + name for name in all_names["remaining-natural"][5:])),
    "host-first": ("(FullyQualifiedName=" + host_success
                   + "&((DisplayName~type: 58919&DisplayName~active: True&DisplayName~explain: False)"
                   + "|(DisplayName~type: 58972&DisplayName~active: False&DisplayName~explain: True)))"
                   + "|(FullyQualifiedName=" + host_refusal
                   + "&((DisplayName~type: 58919&DisplayName~explain: False)"
                   + "|(DisplayName~type: 58972&DisplayName~explain: True)))"),
}
expected_names = {"natural-a": all_names["remaining-natural"][:4],
                  "natural-b": all_names["remaining-natural"][4:],
                  "host-first": [all_names["host"][i] for i in [4, 7, 10, 13]],
                  "affected-default": [inactive + "(type: 58919)"]}
assert not set(expected_names["natural-a"]) & set(expected_names["natural-b"])
assert set(expected_names["natural-a"] + expected_names["natural-b"]) == set(all_names["remaining-natural"])
expected = 1 if args.group == "affected-default" else 4
assert len(expected_names[args.group]) == expected
failure_reserve = run_guard if args.group in {"affected-default", "natural-b"} else 128 * 1024 * 1024
log_reserve = 1024 * 1024 if args.group == "natural-b" else 0
store_budget = 20 * 1024 * 1024 if args.group == "host-first" else 0
out.mkdir(parents=True)
command = [str(sdk), "build" if args.kind == "build" else "test",
           "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "--no-restore", "-c", "Release", "-m:1", "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.kind != "build":
    command += ["--no-build", "--filter", filters[args.group]]
if args.kind == "list":
    command += ["--list-tests"]
elif args.kind == "test":
    command += ["--logger", "trx", "--results-directory", str(out),
                "--", "xUnit.StopOnFail=true", "xUnit.ParallelizeTestCollections=false"]
receipt = {"head": head, "sdk_version": version, "command": command, "source_before": sources,
           "free_before": shutil.disk_usage(root).free, "capture_success": False,
           "passed": False, "group": args.group, "expected_count": expected,
           "expected_names": expected_names[args.group], "discovery_only": args.kind == "list",
           "prior_output_bytes": prior, "budget_bytes": limit, "stop_reserve_bytes": reserve,
           "failure_capture_reserve_bytes": failure_reserve, "planned_store_budget_bytes": store_budget,
           "run_output_guard_bytes": failure_reserve if args.group in {"affected-default", "natural-b"} else None,
           "failure_quota_scope": "shared process run" if args.group == "natural-b" else "single capture",
           "planned_log_receipt_reserve_bytes": log_reserve,
           "stop_on_first_failure": args.kind == "test"}

try:
    with ValidationSlot(root, "T197-next-" + args.kind, "heavy") as slot:
        assert head == git(root, "rev-parse", "HEAD").strip()
        assert shutil.disk_usage(root).free > 1024 * 1024 * 1024
        assert prior < limit - reserve
        if args.kind == "test":
            assert prior + store_budget + failure_reserve + reserve + log_reserve < limit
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
    receipt["source_after"] = source_hashes()
    result = receipt["execution"]
    receipt["passed"] = result["exit_code"] == 0 and not result["timed_out"]
    receipt["passed"] &= not receipt.get("stop_reason")
    receipt["passed"] &= sources == receipt["source_after"]
    if args.kind == "test":
        counts, errors, names = [], [], []
        for trx in out.glob("*.trx"):
            try:
                for node in ET.parse(trx).getroot().iter():
                    if node.tag.rsplit("}", 1)[-1] == "Counters":
                        counts.append(dict(node.attrib))
                    elif node.tag.rsplit("}", 1)[-1] == "UnitTestResult":
                        names.append(node.attrib.get("testName", ""))
            except ET.ParseError as error:
                errors.append({"path": str(trx), "error": str(error)})
        receipt["counts"] = counts
        receipt["trx_errors"] = errors
        receipt["executed_names"] = names
        receipt["passed"] &= counters_pass(counts, expected) and not errors
        receipt["passed"] &= len(names) == expected and set(names) == set(expected_names[args.group])
    elif args.kind == "list":
        names = [line.strip() for line in (out / "output.log").read_text(encoding="utf-8").splitlines()
                 if line.strip().startswith(prefix)]
        receipt["discovered_names"] = names
        receipt["passed"] &= len(names) == expected and set(names) == set(expected_names[args.group])
except BaseException as error:
    receipt["error"] = str(error)
    receipt["cancelled"] = isinstance(error, KeyboardInterrupt)
    raise
finally:
    receipt["new_outputs"], receipt["changed_build_bytes"], receipt["log_trx_bytes"] = output_sizes()
    receipt["output_bytes"] = (sum(receipt["new_outputs"].values()) + receipt["changed_build_bytes"]
                               + receipt["log_trx_bytes"])
    receipt["cumulative_output_bytes"] = prior + receipt["output_bytes"]
    if args.kind == "test" and args.group in {"affected-default", "natural-b"}:
        markers = [str(p.relative_to(root)) for parent in receipt["new_outputs"]
                   for p in (root / parent).rglob("capture-incomplete.txt")]
        capture_errors = [str(p.relative_to(root)) for parent in receipt["new_outputs"]
                          for p in (root / parent).rglob("capture-error.txt")]
        receipt["capture_incomplete_markers"] = markers
        receipt["capture_error_files"] = capture_errors
        execution = receipt.get("execution", {})
        receipt["failure_capture_may_be_incomplete"] = bool(
            receipt.get("stop_reason") or markers or capture_errors or execution.get("timed_out")
            or receipt.get("cancelled") or receipt.get("error") or execution.get("error")
            or receipt.get("trx_errors") or not receipt.get("counts")
            or not receipt.get("passed"))
        receipt["passed"] &= receipt["output_bytes"] < run_guard
    receipt["passed"] &= receipt["cumulative_output_bytes"] < limit
    receipt["free_after"] = shutil.disk_usage(root).free
    try:
        write_json(out / "result.json", receipt)
    except BaseException as error:
        receipt["passed"] = False
        receipt["failure_capture_may_be_incomplete"] = True
        receipt["receipt_write_error"] = repr(error)
        print(json.dumps({"receipt": str(out / "result.json"), **receipt}, ensure_ascii=False), flush=True)
        raise
    print(json.dumps({"receipt": str(out / "result.json"), **receipt}, ensure_ascii=False), flush=True)
sys.exit(0 if receipt["passed"] else 1)
