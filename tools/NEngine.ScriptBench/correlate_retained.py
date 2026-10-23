"""Correlate existing same-PID/tick endpoints only; no workload, fetch, trace or sampler."""
import hashlib
from pathlib import Path
import re
import sys
import zipfile


def correlate(path):
    if zipfile.is_zipfile(path):
        with zipfile.ZipFile(path) as archive:
            assert len(archive.namelist()) == 1
            raw = archive.read(archive.namelist()[0])
    else:
        raw = Path(path).read_bytes()
    print("original_bytes", len(raw), "sha256", hashlib.sha256(raw).hexdigest())
    records = [(i + 1, dict(re.findall(r"(\w+)=([^\s]+)", line)))
               for i, line in enumerate(raw.decode("utf-8-sig").splitlines())]
    for line, violation in records:
        if violation.get("diagnostic") != "timing-violation":
            continue
        scenario, pid, tick = violation["scenario"], violation["pid"], int(violation["tick"])
        frequency = int(violation["timestamp_frequency"])
        print("violation original_line", line, violation)
        for number, row in records:
            if row.get("scenario") != scenario:
                continue
            if row.get("raw_tick") in {str(tick - 1), str(tick), str(tick + 1)}:
                print("raw_original_line", number, row)
            if row.get("pid") != pid or row.get("tick") not in {str(tick - 1), str(tick), str(tick + 1)}:
                continue
            if row.get("diagnostic") == "phase":
                print("phase_original_line", number, row)
            if row.get("diagnostic") == "step-wall-window":
                print("wall_endpoints_original_line", number, row)
            if row.get("diagnostic") == "run-spans":
                def span(a, b):
                    return (int(row[b]) - int(row[a])) * 1000 / frequency
                print("run_endpoints_original_line", number, row)
                print("derived_ms tick", row["tick"], "setup_snapshot", span("run_entered_at", "snapshot_done_at"),
                      "parallel", span("parallel_entered_at", "parallel_joined_at"),
                      "results", span("parallel_joined_at", "results_done_at"),
                      "snapshot_thread_bytes", row["snapshot_thread_allocated_bytes"])
            if row.get("tick") == str(tick) and row.get("diagnostic") in {"owner", "owner-span"}:
                print("owner_original_line", number, row)
    print("No Publish/kernel/World absolute endpoints retained here; only phase aggregates are available.")
    print("Snapshot span includes Run setup, not pure serialization/CPU; owner parallel spans cannot be summed.")
    print("CPU counters have wider read brackets/quantization; no GC/wait/scheduler/source cause is identified.")


if __name__ == "__main__":
    correlate(sys.argv[1])
