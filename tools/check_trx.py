"""Fail when an executed test project has zero assertions recorded as tests, failures, or skips."""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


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


counts, projects = trx_counts(sys.argv[1], allow_empty_projects="--filtered" in sys.argv)
if projects == 0 or counts["total"] == 0 or counts["passed"] != counts["total"]:
    raise SystemExit("Test evidence missing, empty, failed, or skipped: " + str(counts))
print({"projects": projects, **counts})
