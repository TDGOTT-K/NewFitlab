"""Read-only accounting of the fixed ten-row T191 execution; never invokes an engine or writes evidence."""
import argparse
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
parser = argparse.ArgumentParser()
parser.add_argument("--negative", action="store_true")
parser.add_argument("--metadata", action="store_true")
args = parser.parse_args()
RUN = ROOT / "artifacts/T191" / ("test-cd33de872c35488e899d8816ebb0d01b" if args.metadata else
                                "test-706d778118cf4bdfb86ebfd21d2873f0" if args.negative else
                                "test-c3ec4c7593374086a3f8b3b63af2a6e2")
RUNTIME = ROOT / "docs/requests/T191/testing/runtime"
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}

def load(path):
    return json.loads(path.read_text(encoding="utf-8"))

def size(path):
    return sum(p.stat().st_size for p in path.rglob("*") if p.is_file())

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

result = load(RUN / "result.json")
slot = load(Path(result["slot"]))
assert slot["state"] == "finished" and slot["error"] is None
trx = next((RUN / "trx").glob("*.trx"))
rows = []
for row in ET.parse(trx).findall(".//t:UnitTestResult", NS):
    assert row.get("outcome") == "Passed"
    text = row.find("t:Output/t:StdOut", NS).text
    match = re.fullmatch(r"T191_CAPTURE process=(\d+); sample=(\S+); runtime_before=(\d+); runtime_after=(\d+)",
                         text.strip())
    assert match, text
    pid, sample, before, after = match.groups()
    rows.append((int(before), int(after), int(pid), sample, row.get("testName")))
rows.sort()
expected = 6 if args.metadata else 4 if args.negative else 10
assert len(rows) == expected and len({r[2] for r in rows}) == 1
assert rows[-1][1] - rows[0][0] == result["runtime_new_bytes"]
cases = []
for i, (before, after, pid, sample, name) in enumerate(rows):
    if i:
        assert rows[i - 1][1] == before
    matches = list(RUNTIME.glob(sample + "-*"))
    assert len(matches) == 1, (sample, matches)
    case = matches[0]
    summary_path = case / "recording-summary.json"
    summary = load(summary_path)
    key = summary["sealedContentKey"]
    store = RUNTIME / "shared/stores" / key
    source = load(store / "source-lock.json")
    stat = (store / "source-lock.json").stat()
    created = getattr(stat, "st_birthtime", stat.st_ctime)
    assert slot["acquired"] <= created <= slot["finished"]
    archive = store / "store-input.zip"
    assert sha(archive) == source["Sha256"]
    assert (store / "sealed-content.txt").read_text() == key
    public = summary["publicDiagnostics"]
    native = summary["nativeDiagnostics"]
    assert not public["StaticCoverageComplete"] and not public["Errors"] and not public["Warnings"]
    assert not native["hasPlan"] and not native["StateDiagnostics"] and not native["SkillDiagnostics"]
    assert len(public["Coverage"]) == len(native["Coverage"]) == 56
    for left, right in zip(public["Coverage"], native["Coverage"]):
        assert (left["SourceId"], left["EffectId"], left["Name"], left["MatchedTargets"]) == (
            right["SourceId"], right["EffectId"], right["Name"], right["TargetCount"])
        assert right["DeclaredState"] is not None
        for field in ("EffectSource", "TypeDogmaSource"):
            assert right[field]["recordsSha256"] == summary["content"]["recordsSha256"]
            assert not right[field]["fullFilesPersisted"] and "File" not in right[field]
    target = next(r for r in native["Coverage"] if r["SourceId"] == "module.tackle" and r["EffectId"] == 5934)
    attribute = None if args.metadata else int(sample.split("-")[1])
    declaration = target["Error"]["Declaration"]
    code = "EVE_WARP_METADATA" if args.metadata else "EVE_WARP_VALUE" if args.negative else "EVE_WARP_ATTRIBUTE"
    assert declaration["Code"] == native["Error"]["Code"] == code
    assert declaration["Path"] == ("effects[5934]" if args.metadata else "module.tackle/" + str(attribute))
    detail = ("Warp disruption activation or complete target modifier set differs from admitted metadata."
              if args.metadata else
              "Positive duration/scrambler strength and nonnegative disruptor strength/cost/range required."
              if args.negative else "Explicit source attribute with admitted unit required: " + declaration["Path"])
    assert declaration["Detail"] == detail
    failure = summary["compileDiagnostics"]
    assert failure["Code"] == "EVE_COMPILE_COVERAGE" and failure["Details"] is None and failure["Issues"] is None
    assert failure["Message"] == "Only admitted, resource-valid fixed fitting graphs can be compiled."
    assert not summary["content"]["fullFilesPersisted"]
    # Archive union count is read from every actual ZIP entry, not inherited from a label or prior case.
    import zipfile
    with zipfile.ZipFile(archive) as zip_file:
        union_rows = sum(len(zip_file.read(entry).splitlines()) for entry in zip_file.infolist())
        expanded = sum(entry.file_size for entry in zip_file.infolist())
    assert expanded == source["ExpandedBytes"]
    import_upper = 8 * expanded + 1024 * union_rows + 131072
    metadata_bytes = (store / "source-lock.json").stat().st_size + (store / "sealed-content.txt").stat().st_size
    peak = before - rows[0][0] + archive.stat().st_size + import_upper + metadata_bytes
    assert after - before == size(case) + size(store)
    assert sorted(p.name for p in case.iterdir()) == ["derived-request.json", "recording-summary.json"]
    cases.append({"sample": sample, "trx_test_name": name, "pid": pid, "case": case.name,
                  "runtime_before": before, "runtime_after": after, "new_bytes": after - before,
                  "case_bytes": size(case), "summary_sha256": sha(summary_path), "content": summary["content"],
                  "sealed_content_key": key, "new_store_bytes": size(store),
                  "source_lock_created_during_this_run": True,
                  "imported_bytes": size(store / "store"), "union_rows": union_rows,
                  "unused_import_reservation_refunded_bytes": import_upper - size(store / "store"),
                  "store_files": sum(1 for p in store.rglob("*") if p.is_file()),
                  "expanded_bytes": expanded, "import_reserved_upper_bytes": import_upper,
                  "reconstructed_temporary_reservation_peak_bytes": peak,
                  "archive_bytes": archive.stat().st_size, "archive_sha256": sha(archive),
                  "public_rows": 56, "native_rows": 56, "public_errors_warnings": [0, 0],
                  "native_declared_states_all_present": True, "compile_code": failure["Code"],
                  "native_code": native["Error"]["Code"], "validate_declaration": declaration})
assert len({c["sealed_content_key"] for c in cases}) == expected
output = {"execution_sha": result["actual_head"], "producer_sha": "39e421bb50c5b766e140db04808bb6a47b8ab8ef",
          "run": str(RUN.relative_to(ROOT)), "result": result, "actual_slot": slot,
          "result_sha256": sha(RUN / "result.json"), "log_sha256": sha(RUN / "command.log"),
          "trx": str(trx.relative_to(RUN)), "trx_sha256": sha(trx), "cases_in_execution_order": cases,
          "run_bytes_including_receipt": size(RUN), "total_new_bytes": result["runtime_new_bytes"] + size(RUN),
          "actual_new_stores": expected, "new_complete_records_data_files": 0,
          "shared_blob_files_after": sum(1 for p in (RUNTIME / "shared/blobs").iterdir() if p.is_file()),
          "shared_blob_bytes_after": size(RUNTIME / "shared/blobs"),
          "actual_imported_bytes": sum(c["imported_bytes"] for c in cases),
          "reconstructed_temporary_peak_bytes": max(c["reconstructed_temporary_reservation_peak_bytes"]
                                                    for c in cases),
          "peak_scope": "Reconstructed from actual sequential case deltas and every store archive/source/metadata; "
                        "not instrumented live reserved-field telemetry",
          "compiled_test_sha256": sha(ROOT / "tests/NEngine.Integration.Tests/bin/Release/net10.0/"
                                      "NEngine.Integration.Tests.dll"),
          "compiled_admission_sha256": sha(ROOT / "src/NEngine.Admission/bin/Release/net10.0/"
                                           "NEngine.Admission.dll"),
          "build_run": ("artifacts/T191/build-41daa5c0d8424f4aa48307290e13938d" if args.metadata else
                        "artifacts/T191/build-bc342d72d43749cfbbf617812a237ac4" if args.negative else
                        "artifacts/T191/build-01328755e2a34b1fa82094b06770af43"),
          "no_production_change": True, "cancel_and_failure_capture_exercised": False,
          "absence_default_scope": "Pilot no-state/no-coverage ran. No original117 sample explicitly removes "
                                   "nonpilot TypeDogma; dedicated absence/all-default branch unverified",
          "remaining_negative_rows": [] if args.negative or args.metadata else [[6, -1], [73, 0], [54, -1], [105, -1]],
          "remaining_scope": "Other original117 families and final-pin fullscope not executed by this batch; "
                             "no full117/199 grant; 196 belongs to worker3"}
print(json.dumps(output, indent=2))
