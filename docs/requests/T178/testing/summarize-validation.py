"""Collect ordinary command/TRX results for the one tested T178 commit."""
import json
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
HEAD = "1b7b98e0f50bc28d92e216932e609f1700ae03a6"
filters = {"PropulsionReferenceTests": 6, "PropulsionFormulaTests": 4, "PropulsionHostTests": 6,
           "PropulsionAdapterTests.Original_natural_and_wrong_family": 1,
           "PropulsionAdapterTests.Admitted_wrong_units": 4, "PropulsionAdapterTests.Nonempty_declarations": 2}
filters.update({"PropulsionAdapterTests.Recorded_attribute_" + str(i): 1 for i in (20, 567, 796, 4, 37, 554, 552)})
rows = []
for path in sorted((ROOT / "artifacts/resumed178").glob("test-*/result.json")):
    result = json.loads(path.read_text())
    if result["actual_head"] != HEAD:
        continue
    assert result["exit_code"] == 0 and not result["timed_out"]
    filter_value = result["command"][result["command"].index("--filter") + 1]
    key = filter_value.removeprefix("FullyQualifiedName~")
    trxs = list(path.parent.glob("trx/*.trx"))
    assert len(trxs) == 1
    counters = ET.parse(trxs[0]).find(".//{*}Counters").attrib
    assert int(counters["total"]) == filters[key] == int(counters["passed"])
    assert int(counters["failed"]) == 0 and int(counters["notExecuted"]) == 0
    rows.append({"filter": filter_value, "passed": filters[key], "failed": 0, "skipped": 0,
                 "seconds": result["seconds"], "receipt": str(path), "trx": str(trxs[0]),
                 "log": str(path.parent / "command.log")})
assert len(rows) == 13 and len({r["filter"] for r in rows}) == 13
runtime = ROOT / "docs/requests/T178/testing/runtime"
directories = list(runtime.iterdir())
assert len(directories) == 113
summary = {"actual_tested_head": HEAD, "production": "34e412ef1cac74bbd6c47b1b3e1eaf16d594aeb1",
           "base": "3ccbedbff2837b02625d25f5937d3890f9154d36", "root": str(ROOT),
           "tests": 30, "passed": 30, "failed": 0, "skipped": 0, "fixture_count": len(directories),
           "runtime_bytes": sum(p.stat().st_size for p in runtime.rglob("*") if p.is_file()),
           "filters": rows, "remaining": "Fixed integrated main Release build and complete .NET regression."}
output = ROOT / "docs/requests/T178/testing/resumed-results.json"
output.write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
print(json.dumps({k: v for k, v in summary.items() if k != "filters"}, indent=2))
