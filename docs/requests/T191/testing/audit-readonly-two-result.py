"""Read completed readonly-two receipts and success summaries; never launch or rewrite evidence."""
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
RUN = ROOT / "artifacts/T191/test-bc49b5e0f2de4397b74981ff59fad35d"
RUNTIME = ROOT / "docs/requests/T191/testing/runtime"
selection = json.loads((ROOT / "docs/requests/T191/testing/metadata-readonly-two-selection.json").read_bytes())
selected = {c["field"]: c for c in selection["cases"]}
result = json.loads((RUN / "result.json").read_bytes())
assert result["actual_head"] == result["head_after"] == "7bbfc901b88417a8cbba8b29242172d72a39d0fd"
assert result["exit_code"] == 0 and not result["timed_out"] and result["cancel_reason"] is None
assert result["error"] is None and result["count_ok"] and not result["trx_errors"]
assert result["prior_output_bytes"] == 147818108
assert result["readonly_store_root"] == selection["readonly_store_root"]
assert result["expected_count"] == result["fixture_cases"] == 2 and not result["capture_success"]
assert result["command"][result["command"].index("--filter") + 1] == selection["filter"]
counts = result["counts"][0]
assert all(counts[k] == "2" for k in ("total", "executed", "passed"))
assert all(counts[k] == "0" for k in counts if k not in ("total", "executed", "passed"))
slot = json.loads(Path(result["slot"]).read_bytes())
assert slot["state"] == "finished" and slot["error"] is None

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def size(path):
    return sum(p.stat().st_size for p in path.rglob("*") if p.is_file())

cases = []
ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
for row in ET.parse(next((RUN / "trx").glob("*.trx"))).findall(".//t:UnitTestResult", ns):
    assert row.get("outcome") == "Passed"
    text = row.find("t:Output/t:StdOut", ns).text
    match = re.search(r"process=(\d+); sample=metadata-([\w-]+); sealed_key=(\w+); "
                      r"runtime_before=(\d+); runtime_after=(\d+)", text)
    pid, field, key, before, after = match.groups()
    expected = selected[field]
    assert key == expected["sealed_key"]
    candidates = list(RUNTIME.glob("metadata-" + field + "-*"))
    assert len(candidates) == 1
    case = candidates[0]
    summary_path = case / "recording-summary.json"
    summary = json.loads(summary_path.read_bytes())
    public, native = summary["publicDiagnostics"], summary["nativeDiagnostics"]
    compile_error = summary["compileDiagnostics"]
    assert not public["StaticCoverageComplete"] and public["Errors"] == public["Warnings"] == []
    assert len(public["Coverage"]) == len(native["Coverage"]) == 56
    assert native["hasPlan"] is False
    assert native["Error"]["Code"] == "EVE_WARP_METADATA"
    assert native["Error"]["Path"] == "effects[5934]"
    assert native["Error"]["Declaration"]["Detail"] == (
        "Warp disruption activation or complete target modifier set differs from admitted metadata.")
    assert compile_error["Code"] == "EVE_COMPILE_COVERAGE"
    assert compile_error["Message"] == "Only admitted, resource-valid fixed fitting graphs can be compiled."
    assert compile_error["Details"] is compile_error["Issues"] is None
    assert summary["sealedContentKey"] == key and summary["content"]["fullFilesPersisted"] is False
    store = summary["storeDiagnostics"]
    archived = Path(selection["readonly_store_root"]) / expected["archive_case"]
    assert Path(store["Directory"]) == archived / "store"
    assert Path(store["Archive"]) == archived / "store-input.zip"
    assert store["readonlyReuse"] is True and store["newStoreWriteBytes"] == 0
    assert store["contentKey"] == key and store["Sha256"] == expected["archive_zip_sha256"]
    assert not (RUNTIME / "shared/stores" / key).exists()
    assert int(after) - int(before) == size(case)
    assert {p.name for p in case.iterdir()} == {"recording-summary.json", "derived-request.json"}
    cases.append({"field": field, "pid": int(pid), "trx_name": row.get("testName"),
                  "runtime_before": int(before), "runtime_after": int(after),
                  "new_bytes": int(after) - int(before), "case_directory": case.name,
                  "summary_sha256": sha(summary_path), "key": key,
                  "store": store, "content": summary["content"]})
cases.sort(key=lambda c: c["runtime_before"])
assert len(cases) == 2 and {c["field"] for c in cases} == set(selected)
assert len({c["pid"] for c in cases}) == 1
assert sum(c["new_bytes"] for c in cases) == result["runtime_new_bytes"]
assert cases[0]["runtime_after"] == cases[1]["runtime_before"]
artifacts = {str(p.relative_to(RUN)): sha(p) for p in RUN.rglob("*") if p.is_file()}
print(json.dumps({"result": result, "run_bytes_including_receipt": size(RUN), "artifact_sha256": artifacts,
                  "cases_in_execution_order": cases,
                  "limitations": "No C store rehash or engine. Failed capture/cancellation/quota stop unexercised."},
                 indent=2))
