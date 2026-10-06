"""Read only the completed stop6441 receipt/TRX/summaries; no engine, C-store rehash or evidence writes."""
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
REQUESTS = ROOT / "docs/requests/T191/testing"
INDEX_PATH = REQUESTS / "stop-readonly-four-result.json"
index = json.loads(INDEX_PATH.read_bytes())
selection = json.loads((REQUESTS / "stop-readonly-four-selection.json").read_bytes())
run = ROOT / index["run"]
result = json.loads((run / "result.json").read_bytes())
assert result["actual_head"] == result["head_after"] == index["execution_sha"]
assert result["exit_code"] == 0 and not result["timed_out"] and result["cancel_reason"] is None
assert result["error"] is None and result["trx_errors"] == [] and result["count_ok"]
assert result["expected_count"] == result["fixture_cases"] == 4 and not result["capture_success"]
assert result["prior_output_bytes"] == index["bytes"]["actual_argv_prior"]
assert result["readonly_store_root"] == selection["readonly_store_root"]
for counters in result["counts"]:
    assert all(counters[key] == "4" for key in ("total", "executed", "passed"))
    assert all(value == "0" for key, value in counters.items() if key not in ("total", "executed", "passed"))
slot = json.loads(Path(result["slot"]).read_bytes())
assert slot["state"] == "finished" and slot["error"] is None
assert slot["child_pid"] == index["job_child_pid"]
files = [p for p in run.rglob("*") if p.is_file()]
assert sum(p.stat().st_size for p in files) == index["bytes"]["full_run_including_receipt"]
for identity in index["original_run_files"]:
    raw = (run / identity["file"]).read_bytes()
    assert len(raw) == identity["bytes"] and hashlib.sha256(raw).hexdigest() == identity["sha256"]
ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
trx = ET.parse(next((run / "trx").glob("*.trx")))
rows = sorted(trx.findall(".//t:UnitTestResult", ns), key=lambda row: row.get("startTime"))
discovery = json.loads((ROOT / selection["discovery"]["run"] / "result.json").read_bytes())
assert len(rows) == 4 and {r.get("testName") for r in rows} == set(discovery["names"])
assert all(r.get("outcome") == "Passed" for r in rows)
actual_fields = [re.search(r'field: "([^"]+)"', r.get("testName")).group(1) for r in rows]
assert actual_fields == [case["field"] for case in index["cases_in_execution_order"]]
runtime_bytes = 0
for case in index["cases_in_execution_order"]:
    prior = next(c for c in selection["cases"] if c["field"] == case["field"])
    directory = REQUESTS / "runtime" / case["directory"]
    assert {p.name for p in directory.iterdir()} == {"derived-request.json", "recording-summary.json"}
    size = sum(p.stat().st_size for p in directory.iterdir())
    assert size == case["new_bytes"]
    runtime_bytes += size
    raw = (directory / "recording-summary.json").read_bytes()
    assert hashlib.sha256(raw).hexdigest() == case["summary_sha256"]
    summary = json.loads(raw)
    assert summary["caseId"] == case["directory"]
    assert summary["sealedContentKey"] == case["sealed_content_key"] == prior["sealed_content_key"]
    content = summary["content"]
    assert content["recordsCount"] == 4656 and content["fullFilesPersisted"] is False
    assert content["recordsSha256"] == case["records_sha256"] and content["dataSha256"] == case["data_sha256"]
    public, native, compile_error = (summary[key] for key in
                                     ("publicDiagnostics", "nativeDiagnostics", "compileDiagnostics"))
    assert public["StaticCoverageComplete"] is False and public["Errors"] == public["Warnings"] == []
    assert len(public["Coverage"]) == len(native["Coverage"]) == 56
    assert [(r["SourceId"], r["EffectId"], r["Name"]) for r in public["Coverage"]] == [
        (r["SourceId"], r["EffectId"], r["Name"]) for r in native["Coverage"]]
    assert native["hasPlan"] is False and native["StateDiagnostics"] == native["SkillDiagnostics"] == []
    assert compile_error["Code"] == "EVE_COMPILE_COVERAGE"
    assert compile_error["Message"] == "Only admitted, resource-valid fixed fitting graphs can be compiled."
    assert compile_error["Details"] is compile_error["Issues"] is None
    error = native["Error"]
    assert error["Code"] == "EVE_WARP_STOP_EFFECT" and error["Path"] == "effects[6441]"
    declaration = error["Declaration"]
    assert declaration["Code"] == error["Code"] and declaration["Path"] == error["Path"]
    assert declaration["Detail"] == "Referenced fighter propulsion effect identity or timing metadata differs."
    assert declaration["ModifierIndex"] is None and declaration["Source"]["id"] == 6441
    target = [r for r in public["Coverage"] if r["SourceId"] == "module.tackle" and r["EffectId"] == 5934]
    assert len(target) == 1 and target[0]["Reason"] == error["Code"]
    assert target[0]["Status"] == "unsupported_static" and target[0]["MatchedTargets"] is None
    for row in native["Coverage"]:
        assert row["DeclaredState"]["InstanceId"] == row["SourceId"]
        for source in (row["TypeDogmaSource"], row["EffectSource"]):
            assert source["caseId"] == case["directory"] and source["recordsSha256"] == content["recordsSha256"]
            assert source["fullFilesPersisted"] is False and "File" not in source
            assert 0 <= source["index"] < content["recordsCount"]
    store = summary["storeDiagnostics"]
    archived = Path(selection["readonly_store_root"]) / prior["archive_case"]
    assert Path(store["Directory"]) == archived / "store"
    assert Path(store["Archive"]) == archived / "store-input.zip"
    assert store["Sha256"] == prior["zip_sha256"] and store["contentKey"] == prior["sealed_content_key"]
    assert store["readonlyReuse"] is True and store["newStoreWriteBytes"] == 0
    assert not (REQUESTS / "runtime/shared/stores" / prior["sealed_content_key"]).exists()
assert runtime_bytes == result["runtime_new_bytes"] == index["bytes"]["runtime_new_bytes"]
assert runtime_bytes + index["bytes"]["full_run_including_receipt"] == index["bytes"]["invocation_new_bytes"]
assert result["prior_output_bytes"] + index["bytes"]["invocation_new_bytes"] == index["bytes"]["before_index_audit"]
assert INDEX_PATH.stat().st_size + Path(__file__).stat().st_size == index["bytes"]["index_and_audit_bytes"]
assert index["bytes"]["before_index_audit"] + index["bytes"]["index_and_audit_bytes"] == index["bytes"]["final_ledger"]
print("PASS strict4/fullSHA/ordereddiagnostics/readonlyidentities/actualbytes; original receipts unchanged; native0")
