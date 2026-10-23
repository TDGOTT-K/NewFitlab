"""Offline verification only: retained structural counts and one baseline/head parity pair."""
import hashlib
import json
from pathlib import Path
import zipfile


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def main():
    with zipfile.ZipFile(Path(__file__).with_name("raw.zip")) as archive:
        selection = json.loads(archive.read("frame-lock-selection.json"))
        baseline = json.loads(archive.read("819-parity-baseline.json"))
        head = json.loads(archive.read("819-parity-head.json"))
        harness = archive.read("Program.cs")
    assert selection["pin"] == "e12157277a5d41947b3d618d9eda489c5636a9db"
    assert selection["capacity"] == 7 and len(selection["rows"]) == 100
    assert selection["totals"] == {
        "containsCalls": 10000, "containsSlotReads": 69400,
        "proposedSlotReads": 700, "unchangedPendingReads": 700,
    }
    hulls = selection["hulls"]
    for row in selection["rows"]:
        slots = row["slots"]
        reads = sum(next((i + 1 for i, (t, locked) in enumerate(slots) if locked and t == target),
                         len(slots)) for target in hulls)
        ordered = [target for target in hulls if any(t == target and locked for t, locked in slots)]
        assert row["containsSlotReads"] == reads
        assert row["orderedLocks"] == ordered == row["ownedRaw"]["locks"]
    for case in selection["synthetic"]:
        assert case["orderedOld"] == case["orderedMask"]
    for data in (baseline, head):
        assert data["pass"] and data["failures"] == [] and len(data["rows"]) == 2
        assert data["metadata"]["harnessSourceSha256"] == sha(harness)
        assert [row["ticks"] for row in data["rows"]] == [0, 10]
        for row in data["rows"]:
            assert sha(row["utf8"].encode()) == row["sha256"]
    assert baseline["inputs"] == head["inputs"], "Input identity differs"
    assert baseline["rows"] == head["rows"], "Complete ordered frames/records/observations differ"
    for key in ("runtime", "sourceLockSha256", "environment"):
        assert baseline["metadata"][key] == head["metadata"][key], key
    print("PASS: 100 retained structural rows; 4 synthetic cases; 2 exact baseline/head payloads.")
    print("Completed slot reads: 69400 -> 700; pending 700 unchanged. No timing/end-to-end/cause claim.")


if __name__ == "__main__":
    main()
