"""Execute fixed suites; content hashes detect stale source and altered evidence."""
import hashlib
import json
import os
import platform
import subprocess
import sys
import time
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

from .model import AssetDiscovery, fingerprint, git, read_json, write_json
from .environment import stored_environment
from .processes import execute
from .resources import ValidationSlot
from .executables import suite_environment
from .source_snapshot import SourceReads


def file_hash(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def trx_counts(directory, allow_empty_projects=False):
    totals = {"total": 0, "passed": 0, "failed": 0, "notExecuted": 0}
    reports = list(Path(directory).rglob("*.trx"))
    for path in reports:
        counter = ET.parse(path).find(".//{*}Counters")
        if counter is None:
            raise ValueError("TRX has no counters: " + str(path))
        for key in totals:
            totals[key] += int(counter.attrib.get(key, "0"))
        if int(counter.attrib["total"]) == 0 and not allow_empty_projects:
            raise ValueError("test project executed zero tests: " + str(path))
    return totals, len(reports)


def run_suite(root, name, spec):
    lane = "light" if name in ("handoff", "oracle", "patched-oracle") else "heavy"
    with ValidationSlot(root, name, lane) as slot:
        return _run_suite(root, name, spec, slot)


def _run_suite(root, name, spec, slot):
    root = Path(root).resolve()
    run_id = name + "-" + uuid.uuid4().hex[:12]
    out = root / "evidence" / run_id
    out.mkdir(parents=True)
    before = fingerprint(root, spec["inputs"], spec.get("asset_inputs", ()))
    command = [s.replace("{root}", str(root)).replace("{out}", str(out)) for s in spec["command"]]
    started = time.time()
    log = out / "output.log"
    environment = suite_environment(root, command, stored_environment(root))
    try:
        execution = execute(command, root, log, spec["timeout_seconds"], environment=environment, slot=slot)
    except OSError as error:
        execution = {"exit_code": 127, "timed_out": False, "error": str(error), "error_type": type(error).__name__}
    code, timed_out = execution["exit_code"], execution["timed_out"]
    after = fingerprint(root, spec["inputs"], spec.get("asset_inputs", ()))
    checks = {"exit_zero": code == 0, "not_timed_out": not timed_out, "inputs_unchanged": before == after}
    counts = None
    if "min_tests" in spec:
        try:
            counts, projects = trx_counts(out)
            checks["asserted_tests"] = counts["passed"] >= spec["min_tests"]
            checks["all_passed"] = counts["total"] == counts["passed"]
            checks["no_skips"] = counts["notExecuted"] == counts["failed"] == 0
            checks["test_projects"] = projects >= spec.get("min_projects", 1)
        except (ValueError, ET.ParseError) as error:
            checks["valid_test_report"] = False
            counts = {"error": str(error)}
    if "min_python_tests" in spec:
        result_path = out / "python-tests.json"
        checks["python_report_present"] = result_path.is_file()
        if result_path.is_file():
            counts = read_json(result_path)
            checks["python_tests_executed"] = counts["total"] >= spec["min_python_tests"]
            checks["python_no_failures_or_skips"] = counts["failures"] == counts["errors"] == counts["skipped"] == 0
    artifacts = {p.relative_to(root).as_posix(): file_hash(p) for p in out.rglob("*") if p.is_file()}
    result = {"schema": 1, "id": run_id, "suite": name, "suite_spec": spec,
              "head": git(root, "rev-parse", "HEAD"), "started_utc": started,
              "working_tree_dirty": bool(git(root, "status", "--porcelain")),
              "duration_seconds": round(time.time() - started, 3), "command": command,
              "resource": {"lane": slot.data["lane"], "receipt": str(slot.path),
                           "wait_seconds": round(slot.data["acquired"] - slot.data["requested"], 3)},
              "exit_code": code, "checks": checks, "passed": all(checks.values()),
              "execution": execution,
              "environment": {"platform": platform.platform(), "machine": platform.machine(),
                              "python": sys.version},
              "source": before, "artifacts": artifacts, "tests": counts}
    write_json(out / "result.json", result)
    return result


def inspect(root, result, suites):
    spec = suites.get(result["suite"])
    source = fingerprint(root, spec["inputs"], spec.get("asset_inputs", ())) if spec else None
    return _inspect(root, result, spec, source)


def _inspect(root, result, spec, source):
    reasons = []
    if not result["passed"] or not all(result["checks"].values()):
        reasons.append("failed")
    if spec != result["suite_spec"]:
        reasons.append("suite_changed")
    if spec and source != result["source"]:
        reasons.append("source_changed")
    for path, digest in result["artifacts"].items():
        target = Path(root) / path
        if not target.is_file() or file_hash(target) != digest:
            reasons.append("artifact_missing_or_changed:" + path)
    return {"id": result["id"], "current": not reasons, "reasons": reasons,
            "suite": result["suite"], "tests": result.get("tests"),
            "path": "evidence/" + result["id"] + "/result.json"}


def catalog(root, suites, *, discovery=None, result_ids=None):
    if discovery is None:
        with AssetDiscovery(root) as discovery:
            return catalog(root, suites, discovery=discovery, result_ids=result_ids)
    discovery.check_root(root)
    results = []
    sources = {}
    paths = [path for path in sorted((Path(root) / "evidence").glob("*/result.json"))
             if result_ids is None or path.parent.name in result_ids]
    plan_path = Path(root) / "docs/plan/tasks.json"
    with SourceReads([plan_path, *paths], repeat_json_paths=[plan_path]) as source_snapshot:
        for path in paths:
            result = source_snapshot.read_json(path)
            spec = suites.get(result["suite"])
            source = None
            if spec:
                key = (tuple(spec["inputs"]), json.dumps(spec.get("asset_inputs", []), sort_keys=True))
                if key not in sources:
                    sources[key] = fingerprint(root, spec["inputs"], spec.get("asset_inputs", ()),
                                               discovery=discovery, source_snapshot=source_snapshot)
                source = sources[key]
            # Each receipt still checks every artifact with its own fresh read, even when stale.
            results.append(_inspect(root, result, spec, source))
    return results
