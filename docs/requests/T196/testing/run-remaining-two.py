"""T196 last two Natural tests; preserves both failures and excludes all48 prior PASS rows."""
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
test_pin = "4d1b44a694bf42503e985525f7425853321cdcfa"
build_receipt = testing / "runs/build-natural-one-f3b09fbe1bba4989893ab948e86616f0/result.json"
original_path = testing / "first-runs/test-a6dadf41d9944d38a6e025b61d4efe58/result.json"
original_sha = "96faee3a9969081b1ca277f28c5ab167b10682f06afb7225669f5167796f2657"
compiled_binaries = {
    "NEngine.Integration.Tests.dll": "17b566ca0128366f34b5a70eb7a6654156c698858ca3ddfd0d5e920a92bd76ae",
    "NEngine.Integration.Tests.pdb": "f4d81d5a6ab1b41ab7ae01eff7ba7dfbc6cfd104910a36a22b3b84a596185562",
    "NEngine.Admission.dll": "6f290b92e0f17f3dbb226888e3d16589fe2b2570d2e10972822f427ab50fa200",
    "NEngine.Admission.pdb": "37fee5ec21ce3500a537eb9bdc346f3d05231ef785c198db9a90ce2b788538c3",
    "NEngine.Core.dll": "6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f"}
repair_pass_path = testing / "repair-runs/test-e2d585fe89ff4e248ff9210d0076b387/result.json"
repair_pass_sha = "f12283bce9158c9c76115168bcd691957bfc9bcc7c1f278dec6a79d1b3dcc104"
four_pass_path = testing / "next-four-runs/test-811c799de15b4f5ab2f0daa5ef0be43a/result.json"
four_pass_sha = "70074a990ac75797d755a5ba290058f8e8cd27808e4fb81d9c8b7b5e026f907f"
eight_pass_path = testing / "next-eight-runs/test-c5dfaa7293a94a8ab5d6eb1786ff8937/result.json"
eight_pass_sha = "8eefb2eec053c6a19441b9e2f64afe551c8197ebe2bb9d81dd9ae7180429e6c7"
sixteen_pass_path = testing / "next-sixteen-runs/test-be676eb5fa554041bfbde3e50df94e52/result.json"
sixteen_pass_sha = "819a1cfbd7c99c3898f538b3697bfa36c62d3ac43bf5e3649019f6c853c7d250"
fifteen_pass_path = testing / "next-fifteen-runs/test-fcd403cc9bbc495ebcd7ef6708e7f6ad/result.json"
fifteen_pass_sha = "86a7d8cf7f25aeeacca6412c9d98021063c26f21b2fa04c5548ba8a87a5dd09e"
prefix = "NEngine.Integration.Tests.NativeFitting.BurstJammers.BurstJammerTests."
related_failure_path = testing / "related-six-runs/test-dbf08bbce41a4f6d989035e8db62dccc/result.json"
related_failure_sha = "e0a55e3f8417c218ff5de8855e5d446be7545d2f82e8b7c23fb887c577490b9e"
related_failure_trx_sha = "563a382ae7f17eff38b963fb0719f008764f142cb56e3f8db1789d9ee0e2d2e4"
affected_pass_path = testing / "affected-hull-runs/test-005c4b43af3f41f48fcb4d1ef5447e3e/result.json"
affected_pass_sha = "8a4d08c9ee21567858d14e88a28d36624cf69074729cc87f2b499b87d2b922eb"
related_methods = ["Published_family_matches_the_frozen_eleven_real_types",
                   "Real_source_hull_roles_preserve_all_graph_bits"]
selected = [(related_methods[0], None), (related_methods[1], "hull: 640")]
expected_names = [prefix + method + (f"({argument})" if argument else "") for method, argument in selected]
filter_text = "|".join(
    f"(FullyQualifiedName={prefix + method}" + (f"&DisplayName~{argument}" if argument else "") + ")"
    for method, argument in selected)
states = [(True, False, True), (True, True, True), (False, False, True), (False, False, False)]
matrix_method = prefix + "Natural_both_public_entries_match_all_roots_bits_AST_and_sources"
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
    assert args.effective, "No effective remaining2 scope supplied; native execution is held."
    entries = json.loads(git(root, "show", args.effective + ":docs/plan/tasks.json"))["tasks"]
    entry = next(e for e in entries if e["id"] == "T196")
    binding = entry["ao_scope"]
    assert binding["owner"] == "newfitlab-3" and binding["producer_pin"] == producer
    assert Path(binding["author_tree"]).resolve() == root.resolve()
    value = binding["native_scope"]
    assert isinstance(value, str) and "expected2" in value
    assert all(method in value for method in related_methods)
    assert "remaining2" in value.casefold() and "4d1b44a6" in value
    assert "not authorized" not in value.casefold() and "prep only" not in value.casefold()
    card = git(root, "show", args.effective + ":" + entry["card"])
    assert "expected2" in card and "remaining2" in card.casefold()
    assert all(method in card for method in related_methods)
    assert entry["write"] == ["tests/NEngine.Integration.Tests/NativeFitting/BurstJammers/",
                              "docs/requests/T196/testing/"]
    return {"effective": args.effective, "native_scope": value,
            "card_sha256": hashlib.sha256(card.encode("utf-8")).hexdigest()}


def counters_pass(counts):
    successful = ("total", "executed", "passed")
    zero = ("failed", "notExecuted", "error", "aborted", "timeout", "inconclusive", "passedButRunAborted",
            "notRunnable", "disconnected", "warning", "inProgress", "pending")
    try:
        return (len(counts) == 1 and all(int(counts[0].get(key, "-1")) == 2 for key in successful)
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
out = testing / "remaining-two-runs" / (args.kind + "-" + uuid.uuid4().hex)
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
           "binary_before": binary_before, "build_receipt": str(build_receipt.relative_to(root)),
           "original_failed_receipt": str(original_path.relative_to(root)), "original_sha256": original_sha,
           "repair_pass_receipt": str(repair_pass_path.relative_to(root)), "repair_pass_sha256": repair_pass_sha,
           "four_pass_receipt": str(four_pass_path.relative_to(root)), "four_pass_sha256": four_pass_sha,
           "eight_pass_receipt": str(eight_pass_path.relative_to(root)), "eight_pass_sha256": eight_pass_sha,
           "sixteen_pass_receipt": str(sixteen_pass_path.relative_to(root)),
           "sixteen_pass_sha256": sixteen_pass_sha,
           "fifteen_pass_receipt": str(fifteen_pass_path.relative_to(root)),
           "fifteen_pass_sha256": fifteen_pass_sha,
           "related_failed_receipt": str(related_failure_path.relative_to(root)),
           "related_failure_sha256": related_failure_sha,
           "related_failed_trx_sha256": related_failure_trx_sha,
           "affected_pass_receipt": str(affected_pass_path.relative_to(root)),
           "affected_pass_sha256": affected_pass_sha,
           "source_before": sources, "command": command, "sdk_version": version, "expected_names": expected_names,
           "expected_count": 2, "passed": False, "native_execution": args.kind == "test",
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
    assert binary_before == compiled_binaries, "Compiled repair binaries changed."
    assert hashlib.sha256(original_path.read_bytes()).hexdigest() == original_sha
    original = json.loads(original_path.read_text(encoding="utf-8"))
    assert not original["passed"] and original["execution"]["exit_code"] == 1
    assert len(original["counts"]) == 1 and original["counts"][0]["failed"] == "1"
    assert all(build["source_after"][p] == digest for p, digest in sources.items()
               if p != Path(__file__).resolve().relative_to(root).as_posix())
    assert hashlib.sha256(repair_pass_path.read_bytes()).hexdigest() == repair_pass_sha
    repair_pass = json.loads(repair_pass_path.read_text(encoding="utf-8"))
    assert repair_pass["passed"] and repair_pass["execution"]["exit_code"] == 0
    assert repair_pass["counts"][0]["passed"] == "1"
    assert set(expected_names).isdisjoint(repair_pass["executed_names"])
    assert hashlib.sha256(four_pass_path.read_bytes()).hexdigest() == four_pass_sha
    four_pass = json.loads(four_pass_path.read_text(encoding="utf-8"))
    assert four_pass["passed"] and four_pass["execution"]["exit_code"] == 0
    assert four_pass["counts"][0]["passed"] == "4"
    assert set(expected_names).isdisjoint(four_pass["executed_names"])
    assert hashlib.sha256(eight_pass_path.read_bytes()).hexdigest() == eight_pass_sha
    eight_pass = json.loads(eight_pass_path.read_text(encoding="utf-8"))
    assert eight_pass["passed"] and eight_pass["execution"]["exit_code"] == 0
    assert eight_pass["counts"][0]["passed"] == "8"
    assert set(expected_names).isdisjoint(eight_pass["executed_names"])
    assert hashlib.sha256(sixteen_pass_path.read_bytes()).hexdigest() == sixteen_pass_sha
    sixteen_pass = json.loads(sixteen_pass_path.read_text(encoding="utf-8"))
    assert sixteen_pass["passed"] and sixteen_pass["execution"]["exit_code"] == 0
    assert sixteen_pass["counts"][0]["passed"] == "16"
    assert set(expected_names).isdisjoint(sixteen_pass["executed_names"])
    assert hashlib.sha256(fifteen_pass_path.read_bytes()).hexdigest() == fifteen_pass_sha
    fifteen_pass = json.loads(fifteen_pass_path.read_text(encoding="utf-8"))
    assert fifteen_pass["passed"] and fifteen_pass["execution"]["exit_code"] == 0
    assert fifteen_pass["counts"][0]["passed"] == "15"
    assert set(expected_names).isdisjoint(fifteen_pass["executed_names"])
    prior_names = set(repair_pass["executed_names"] + four_pass["executed_names"]
                      + eight_pass["executed_names"] + sixteen_pass["executed_names"]
                      + fifteen_pass["executed_names"])
    family = [580, 2117, 5361, 5363, 5365, 20581, 40690, 40691, 40692, 40693, 40694]
    matrix_names = {matrix_method + f"(type: {type_id}, active: {active}, hot: {hot}, online: {online})"
                    for type_id in family for active, hot, online in states}
    assert len(prior_names) == 44 and prior_names == matrix_names
    assert len(expected_names) == 2 and set(expected_names).isdisjoint(prior_names)
    assert hashlib.sha256(related_failure_path.read_bytes()).hexdigest() == related_failure_sha
    related_failure = json.loads(related_failure_path.read_text(encoding="utf-8"))
    assert not related_failure["passed"] and related_failure["execution"]["exit_code"] == 1
    assert related_failure["counts"][0]["passed"] == "3" and related_failure["counts"][0]["failed"] == "1"
    original_trx = list(related_failure_path.parent.glob("*.trx"))
    assert len(original_trx) == 1
    assert hashlib.sha256(original_trx[0].read_bytes()).hexdigest() == related_failure_trx_sha
    results = [node for node in ET.parse(original_trx[0]).getroot().iter()
               if node.tag.rsplit("}", 1)[-1] == "UnitTestResult"]
    failed_names = [node.attrib["testName"] for node in results if node.attrib["outcome"] == "Failed"]
    passed_names = [node.attrib["testName"] for node in results if node.attrib["outcome"] == "Passed"]
    old_hull_name = prefix + related_methods[1] + "(hull: 22436)"
    assert failed_names == [old_hull_name] and len(passed_names) == 3
    assert set(passed_names + failed_names) == set(related_failure["executed_names"])
    assert hashlib.sha256(affected_pass_path.read_bytes()).hexdigest() == affected_pass_sha
    affected_pass = json.loads(affected_pass_path.read_text(encoding="utf-8"))
    assert affected_pass["passed"] and affected_pass["execution"]["exit_code"] == 0
    assert affected_pass["counts"][0]["passed"] == "1" and affected_pass["executed_names"] == [old_hull_name]
    assert set(passed_names).isdisjoint(prior_names)
    prior_names.update(passed_names)
    assert old_hull_name not in prior_names
    prior_names.add(old_hull_name)
    assert len(prior_names) == 48 and set(expected_names).isdisjoint(prior_names)
    all_related_names = set(expected_names) | set(passed_names) | {old_hull_name}
    assert len(all_related_names) == 6 and prior_names | set(expected_names) == matrix_names | all_related_names
    receipt.update(prior_pass_count=48, prior_pass_names=sorted(prior_names))
    if args.kind == "test":
        receipt["scope_binding"] = native_scope()
        assert not any(p.parent.name.startswith("test-") for p in testing.glob("remaining-two-runs/*/result.json")), \
            "This remaining2 scope has a preserved test attempt; no automatic retry."
    with ValidationSlot(root, "T196-remaining2-" + args.kind, "heavy") as slot:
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
                 if line.strip().startswith(prefix)]
        receipt["discovered_names"] = names
        receipt["passed"] &= len(names) == 2 and sorted(names) == sorted(expected_names)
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
        receipt["passed"] &= counters_pass(counts) and len(names) == 2 and not errors
        receipt["passed"] &= sorted(names) == sorted(expected_names)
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
