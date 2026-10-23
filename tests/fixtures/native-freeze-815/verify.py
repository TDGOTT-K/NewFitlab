"""Recompute retained work counts and native parity only; executes no engine or workload."""
import hashlib
import json
from pathlib import Path
import re
import zipfile


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def count(value):
    if not isinstance(value, (dict, list)):
        return {"objects": 0, "edges": 0, "calls": 1}
    values = list(value.values()) if isinstance(value, dict) else value
    total = {"objects": 1, "edges": len(values), "calls": 1}
    for child in values:
        for key, amount in count(child).items():
            total[key] += amount
    return total


root = Path(__file__).parent
with zipfile.ZipFile(root / "raw.zip") as archive:
    counts = json.loads(archive.read("533-native-freeze-count.json"))
    parity = json.loads(archive.read("815-native-parity.json"))
    print("raw_zip_sha256", sha((root / "raw.zip").read_bytes()))
    assert not parity["failures"] and len(parity["rows"]) == 11
    metadata = parity["metadata"]
    for name in ("current", "baseline"):
        assert sha(metadata[name + "Bootstrap"].encode()) == metadata[name + "Hash"]
    pattern = (r"// Nested fields retain the frozen data references; only pos was rebuilt above\."
               r"\r?\n\s*freeze\(ship\.pos\);")
    replacement = ("freeze(ship.pos); freeze(ship.modules); freeze(ship.locks); "
                   "freeze(ship.locking); freeze(ship.maneuver);")
    assert re.sub(pattern, replacement, metadata["currentBootstrap"]) == metadata["baselineBootstrap"]
    with zipfile.ZipFile(root.parent / "script-buffer-803/raw.zip") as retained:
        raw = retained.read("B.json")
    assert sha(raw) == counts["rawSha256"]
    assert sha((root.parent / "script-buffer-803/raw.zip").read_bytes()) == counts["archiveSha256"]
    data = json.loads(raw)
    assert len(data["snapshots"]) == len(counts["rows"]) == 10
    for snapshot, row, native in zip(data["snapshots"], counts["rows"], parity["rows"]):
        text = snapshot["text"]
        assert sha(text.encode()) == snapshot["sha256"] == row["snapshotSha256"] == native["inputSha256"]
        assert text == native["Text"]
        observation = json.loads(text)
        initial = {key: 0 for key in ("objects", "edges", "calls")}
        repeated = dict(initial)
        for ship in observation["ships"]:
            for key, amount in count(ship).items():
                initial[key] += amount
            for field in ("modules", "locks", "locking", "maneuver"):
                for key, amount in count(ship[field]).items():
                    repeated[key] += amount
        assert initial == row["initial"] and repeated == row["repeated"]
        print("count", row["owner"], initial, repeated)
    for row in parity["rows"]:
        assert sha(row["Text"].encode()) == row["inputSha256"]
        assert row["equal"] and row["baseline"] == row["changed"]
        assert len(row["baseline"]) == 5 and row["baseline"][0] == row["baseline"][2]
        print("parity", row["Id"], [sha(text.encode()) for text in row["baseline"]])
    print("PARITY: 11inputs/44begin calls, complete graph+output bytes, retained history; no timing claim")
