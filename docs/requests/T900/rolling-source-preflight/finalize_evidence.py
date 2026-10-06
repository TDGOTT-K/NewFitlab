"""Audit existing preflight bytes and preserve original receipts; never execute the reference."""
import hashlib
import json
import shutil
from pathlib import Path

OWN = Path(__file__).resolve().parent
ROOT = OWN.parents[3]
RUN = OWN / "run-6703c77fa2d94ea38391145b735b6d9d"


def load(path):
    return json.loads(path.read_bytes())


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def save(path, value):
    path.write_bytes((json.dumps(value, indent=2, ensure_ascii=True) + "\n").encode("utf-8"))


copies = OWN / "original-receipts"
copies.mkdir(exist_ok=True)
for probe in ("6a98b59349fd4cc396ea347a69d7eb4d", "f5442aeb347046839160d4b3a322a196"):
    source = ROOT / "artifacts/probes" / probe
    destination = copies / probe
    destination.mkdir(exist_ok=True)
    for name in ("result.json", "output.log"):
        shutil.copyfile(source / name, destination / name)
        assert sha(source / name) == sha(destination / name)
    resource = Path(load(source / "result.json")["resource_receipt"])
    shutil.copyfile(resource, destination / "resource.json")
    assert sha(resource) == sha(destination / "resource.json")
for source, name in ((ROOT / ".tools/environment/current.json", "prepared.json"),
                     (ROOT / "oracle/raw/ORACLE.json", "ORACLE.json")):
    shutil.copyfile(source, copies / name)
    assert sha(source) == sha(copies / name)
for source in OWN.glob("*.cs"):
    shutil.copyfile(source, RUN / source.name)
shutil.copyfile(OWN / "run_preflight.py", RUN / "run_preflight.py")
before = load(RUN / "identity-before.json")
after = load(RUN / "identity-after.json")
runtime = load(RUN / "runtime-before.json")
assert before["raw_source_files"] == after["raw_source_files"]
assert before["core"]["sha256"] == after["core_sha256"] == runtime["core"]["sha256"]
assert before["core_pdb_sha256"] == after["core_pdb_sha256"] == runtime["core"]["pdbSha256"]
assert len(after["original_files"]) == 31
assert all(row["sha256"] == row["current_sha256"] for row in after["original_files"])
assert before["prepared_receipt_sha256"] == sha(copies / "prepared.json")
oracle = load(copies / "ORACLE.json")
for name, expected in oracle["source_files"].items():
    assert sha(ROOT / "oracle/raw" / name) == expected, name
cases = []
for name in ("natural-single", "natural-no-target", "natural-two-targets"):
    directory = RUN / "observations" / name
    analysis = load(directory / "analysis.json")
    compiled_analysis = load(directory / "compile-analysis.json")
    assert analysis == compiled_analysis
    assert load(directory / "base-traces.json") == load(directory / "exported-base-traces.json")
    assert all(value is None for value in load(directory / "failures.json").values())
    assert load(directory / "export-failure.json") is None
    assert analysis["StaticCoverageComplete"] and not analysis["Errors"]
    traces = load(directory / "base-traces.json")
    cases.append({"name": name, "coverage": load(directory / "1851-coverage.json"),
                  "edges": load(directory / "1851-edges.json"),
                  "errors": analysis["Errors"], "warnings": analysis["Warnings"],
                  "analyze_equals_compile_analysis": True, "both_evaluate_base_equal": True,
                  "selected_traces": {key: value for key, value in traces.items()
                                      if key == "skill.20211/293" or key.endswith("/51")}})
save(OWN / "audit.json", {"acceptance_evidence": False, "run": str(RUN), "cases": cases,
     "actual_loaded_core": runtime["core"], "runtime": runtime["runtime"],
     "complete_raw_oracle_manifest_members_verified": len(oracle["source_files"]),
     "original_file_count": 31, "original_occurrences": len(load(RUN / "original-occurrences.json")),
     "raw_source_before_after_equal": True, "original_file_bytes_unchanged": True,
     "first_failure": "6a98b593: own receipt suffix ValueError after compiler; no public execution",
     "first_child_exit_not_durably_recorded": True})
inventory = [{"path": str(path.relative_to(OWN)).replace("\\", "/"),
              "bytes": path.stat().st_size, "sha256": sha(path)}
             for path in sorted(OWN.rglob("*")) if path.is_file() and path.name != "delivery-index.json"]
save(OWN / "delivery-index.json", inventory)
print(json.dumps({"audit": str(OWN / "audit.json"), "entries": len(inventory),
                  "original_occurrences": len(load(RUN / "original-occurrences.json")),
                  "verified_oracle_members": len(oracle["source_files"])}, ensure_ascii=True))
