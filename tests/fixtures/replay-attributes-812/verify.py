"""Offline recomputation of the one finite producer-selection/follow-up pilot; runs no workload."""
import hashlib
import json
import statistics
from pathlib import Path
from zipfile import ZipFile


def verify():
    with ZipFile(Path(__file__).with_name("raw.zip")) as archive:
        a = json.loads(archive.read("533-attributes-pilot.json"))
        b = json.loads(archive.read("812-attributes-changed.json"))
        for data in (a, b):
            assert data["failures"] == []
            assert len(data["rows"]) == 62
            assert sum(row["mode"] == "observer" for row in data["rows"]) == 30
            assert data["population"]["ships"] == 100
            assert data["population"]["modules"] == "(1800, 700, 700, 0)"
            for mode in ("attributes", "frame"):
                rows = [r for r in data["rows"] if r["mode"] == mode]
                assert [r["i"] for r in rows] == list(range(-6, 10))
                assert all(row["equal"] for row in rows)
            assert data["metadata"]["harnessSourceSha256"] == hashlib.sha256(archive.read(
                "533-attributes-pilot-source.cs" if data is a else "812-attributes-changed-source.cs")).hexdigest()
        assert a["population"] == b["population"]
        for mode in ("attributes", "frame"):
            ar = [r for r in a["rows"] if r["mode"] == mode]
            br = [r for r in b["rows"] if r["mode"] == mode]
            assert [r["outputSha256"] for r in ar] == [r["outputSha256"] for r in br]
            if mode == "attributes":
                assert all((r["returned"], r["retained"], r["discarded"]) == (2000, 0, 2000) for r in ar)
                assert all((r["returned"], r["retained"], r["discarded"]) == (0, 0, 0) for r in br)
                assert all(r["allocated"] == 267200 for r in ar)
                assert all(r["allocated"] == 8000 for r in br)
            else:
                assert all(r["canonicalBytes"] == 678835 for r in ar + br)
                assert [r["Hash"] for r in ar] == [r["Hash"] for r in br]
            for label, data, rows in (("A", a, ar), ("B", b, br)):
                measured = [r for r in rows if r["phase"] == "measured"]
                times = [(r["end"] - r["start"]) * 1000 / data["metadata"]["frequency"] for r in measured]
                allocation = statistics.median(r["allocated"] for r in measured)
                print(f"{label} {mode}: median {statistics.median(times):.6f}ms, "
                      f"range {min(times):.6f}-{max(times):.6f}ms, allocation {allocation:g}B")
    print("All 124 rows retained; input/Cur/canonical frame hashes match. No historical/end-to-end claim.")


if __name__ == "__main__":
    verify()
