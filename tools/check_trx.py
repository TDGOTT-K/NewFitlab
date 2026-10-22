"""Fail when an executed test project has zero assertions recorded as tests, failures, or skips."""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

from check_storage import RECOVERY, describe_storage, storage_snapshot


def read_counters(path):
    try:
        return ET.parse(path).find(".//{*}Counters")
    except (ET.ParseError, OSError) as error:
        # Invalid XML can have other causes; report current capacity, not an unsupported diagnosis.
        size = path.stat().st_size if path.exists() else "missing"
        try:
            storage = describe_storage(storage_snapshot([("results", path.parent)]))
        except OSError as inspection_error:
            storage = f"Storage inspection failed: {inspection_error}"
        raise ValueError(
            f"TRX evidence unreadable: {path} size_bytes={size}: {error}\n{storage}\n"
            f"Empty/truncated TRX can indicate storage exhaustion even if VSTest printed passed. {RECOVERY}"
        ) from error


def trx_counts(directory, allow_empty_projects=False):
    totals = {"total": 0, "passed": 0, "failed": 0, "notExecuted": 0}
    reports = list(Path(directory).rglob("*.trx"))
    for path in reports:
        counter = read_counters(path)
        if counter is None:
            raise ValueError("TRX has no counters: " + str(path))
        for key in totals:
            totals[key] += int(counter.attrib.get(key, "0"))
        if int(counter.attrib["total"]) == 0 and not allow_empty_projects:
            raise ValueError("test project executed zero tests: " + str(path))
    return totals, len(reports)


def main():
    try:
        counts, projects = trx_counts(sys.argv[1], allow_empty_projects="--filtered" in sys.argv)
    except ValueError as error:
        raise SystemExit(str(error)) from error
    if projects == 0 or counts["total"] == 0 or counts["passed"] != counts["total"]:
        raise SystemExit("Test evidence missing, empty, failed, or skipped: " + str(counts))
    print({"projects": projects, **counts})


if __name__ == "__main__":
    main()
