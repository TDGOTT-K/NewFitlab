"""Read exact three-row metadata receipts and summaries; no engine or evidence rewrite."""
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
RUN = ROOT / "artifacts/T191/test-4de245960cce40d1868988baa5982621"
RUNTIME = ROOT / "docs/requests/T191/testing/runtime"
selection_path = ROOT / "docs/requests/T191/testing/metadata-shrunk-three-selection.json"
selection = json.loads(selection_path.read_bytes())
selected = {c["field"]: c for c in selection["cases"]}
result = json.loads((RUN / "result.json").read_bytes())
assert result["actual_head"] == result["head_after"] == "233f932a70f256c1bd3b2ba679bb3729eb9b311e"
assert result["exit_code"] == 0 and not result["timed_out"] and result["cancel_reason"] is None
assert result["error"] is None and result["count_ok"] and not result["trx_errors"]
assert result["prior_output_bytes"] == 122368672
assert result["expected_count"] == result["fixture_cases"] == 3 and not result["capture_success"]
assert result["command"][result["command"].index("--filter") + 1] == selection["filter"]
counts = result["counts"][0]
assert all(counts[k] == "3" for k in ("total", "executed", "passed"))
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
    match = re.search(r"process=(\d+); sample=metadata-(\w+); sealed_key=(\w+); "
                      r"runtime_before=(\d+); runtime_after=(\d+)", text)
    pid, field, key, before, after = match.groups()
    assert key == selected[field]["sealed_key"]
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
    store = RUNTIME / "shared/stores" / key
    lock = json.loads((store / "source-lock.json").read_bytes())
    assert (store / "sealed-content.txt").read_text() == key
    assert lock["Sha256"] == sha(store / "store-input.zip") == selected[field]["archive_zip_sha256"]
    assert lock["ExpandedBytes"] == selected[field]["expanded_bytes"]
    assert int(after) - int(before) == size(case) + size(store)
    cases.append({"field": field, "pid": int(pid), "trx_name": row.get("testName"),
                  "runtime_before": int(before), "runtime_after": int(after),
                  "new_bytes": int(after) - int(before), "case_directory": case.name,
                  "case_bytes": size(case), "summary_sha256": sha(summary_path), "key": key,
                  "archive_sha256": lock["Sha256"], "archive_bytes": lock["Bytes"],
                  "store_files": sum(p.is_file() for p in store.rglob("*")), "store_bytes": size(store),
                  "imported_bytes": size(store / "store"), "content": summary["content"]})
cases.sort(key=lambda c: c["runtime_before"])
assert len(cases) == 3 and {c["field"] for c in cases} == set(selected)
assert len({c["pid"] for c in cases}) == 1
assert sum(c["new_bytes"] for c in cases) == result["runtime_new_bytes"]
for i, c in enumerate(cases):
    assert i == 0 or cases[i - 1]["runtime_after"] == c["runtime_before"]
    c["derived_temporary_import_peak_bytes"] = (c["runtime_before"] - cases[0]["runtime_before"]
        + c["archive_bytes"] + selected[c["field"]]["import_upper_bytes"] + 494)
artifacts = {str(p.relative_to(RUN)): sha(p) for p in RUN.rglob("*") if p.is_file()}
print(json.dumps({"result": result, "run_bytes_including_receipt": size(RUN), "artifact_sha256": artifacts,
                  "cases_in_execution_order": cases,
                  "derived_peak_not_live_telemetry": max(c["derived_temporary_import_peak_bytes"] for c in cases),
                  "limitation": "Read-only audit; cancellation, budget stop and failure-capture unexercised."},
                 indent=2))
