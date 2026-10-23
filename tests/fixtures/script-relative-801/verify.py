"""Offline verification of the predeclared #801 A->B vectors; never runs a benchmark."""
import hashlib
import json
import math
from pathlib import Path
import statistics
import sys
import zipfile


def stats(values):
    values = sorted(values)
    return "/".join(f"{value:.4f}" for value in
                    (statistics.median(values), values[math.ceil(len(values) * .95) - 1], values[-1]))


def read(root, name):
    path = root / name
    if path.exists():
        return path.read_bytes()
    with zipfile.ZipFile(root / "raw.zip") as archive:
        return archive.read(name)


def summarize(raw):
    data = json.loads(raw)
    print("raw_sha256", hashlib.sha256(raw).hexdigest())
    print("UTC", data["started"], data["ended"], "metadata", data["metadata"])
    frequency = data["metadata"]["frequency"]
    assert len(data["overhead"]) == 30
    print("observer_ticks", stats([r["elapsedTicks"] for r in data["overhead"]]))
    print("observer_bytes", stats([r["allocatedBytes"] for r in data["overhead"]]))
    for mode in ("publish", "text", "combined"):
        rows = [r for r in data["local"] if r["mode"] == mode]
        assert [r["i"] for r in rows] == list(range(-11, 30))
        for phase in ("first", "warmup", "measured"):
            selected = [r for r in rows if r["phase"] == phase]
            print("local", mode, phase, "n", len(selected), "ms",
                  stats([r["elapsedTicks"] * 1000 / frequency for r in selected]), "bytes",
                  stats([r["allocatedBytes"] for r in selected]))
    print("setup", data["setup"])
    assert len(data["snapshots"]) == 10 and len(data["inputs"]) == 3
    pairs = boxes = 0
    for snapshot in data["snapshots"]:
        assert hashlib.sha256(snapshot["text"].encode()).hexdigest() == snapshot["sha256"]
        assert snapshot["canonicalEqual"] and snapshot["sha256"] == snapshot["canonicalSha256"]
        observation = json.loads(snapshot["text"])
        relatives = [p for ship in observation["ships"] for p in ship["relative"].values()]
        assert len(relatives) == snapshot["relativePairs"]
        pairs += len(relatives)
        boxes += sum(p[field] is not None for p in relatives for field in ("distance", "angular", "transversal"))
    print("relative_pairs", pairs, "eliminated_property_reads", 4 * pairs, "eliminated_numeric_boxes", boxes)
    assert len(data["ticks"]) == 650 and not data["failures"]
    for burst in (False, True):
        rows = [r for r in data["ticks"] if r["burst"] == burst]
        assert [r["tick"] for r in rows] == list(range(1, 611 if burst else 41))
        for row in rows:
            assert math.isclose(row["wallMs"], (row["end"] - row["start"]) * 1000 / frequency, rel_tol=1e-12)
            assert math.isclose(row["scriptMs"], row["RunMs"] + row["PublishMs"], rel_tol=1e-12)
        for label, selected in (("all", rows), ("warmup", [r for r in rows if r["tick"] <= 10]),
                                ("postwarmup", [r for r in rows if r["tick"] > 10]),
                                ("focus", [r for r in rows if r["focus"]])):
            print("burst", burst, label, "n", len(selected))
            for key in ("wallMs", "scriptMs", "RunMs", "PublishMs", "kernelMs", "processAllocatedBytes",
                        "snapshotAllocatedBytes", "snapshotMs"):
                print(key, stats([r[key] for r in selected]))
            print("violations", [(r["tick"], r["wallMs"], r["scriptMs"]) for r in selected
                                 if r["wallMs"] > 1000 or r["scriptMs"] > 800])
        outcome = next(r for r in data["outcomes"] if r["burst"] == burst)
        assert outcome["focusCount"] == 30 and outcome["timeouts"] == 300
        assert outcome["shots"] > 0 and outcome["repairs"] > 0
    print("outcomes", data["outcomes"], "failures", data["failures"], "pass", data["pass"])
    return data


def main():
    root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent
    a, b = [summarize(read(root, name)) for name in ("A.json", "B.json")]
    assert a["metadata"]["revision"] == a["metadata"]["checkoutRevision"] == (
        "1c1d4a8e3bd8f58425e68e2211efe10dabbba4a0")
    assert b["metadata"]["revision"] == b["metadata"]["checkoutRevision"] == (
        "7ceeeb5fb4be7aa6f1bb8a1bab914c314e5c64b8")
    for key in ("harnessSha256", "harnessSourceSha256", "sourceLockSha256", "environment", "runtime"):
        assert a["metadata"][key] == b["metadata"][key], key
    assert [i["hash"] for i in a["inputs"]] == [i["hash"] for i in b["inputs"]]
    assert a["snapshots"] == b["snapshots"], "Complete owner strings/work populations differ"
    assert [(r["burst"], r["tick"], r["Hash"]) for r in a["ticks"]] == [
        (r["burst"], r["tick"], r["Hash"]) for r in b["ticks"]], "World replay hashes differ"
    print("PARITY: 3inputs, 10full owner strings, 650world hashes, unchanged harness/dependencies/config.")
    print("ALL_TICK_GATES", [all(r["wallMs"] <= 1000 and r["scriptMs"] <= 800 for r in d["ticks"])
                             for d in (a, b)])


if __name__ == "__main__":
    main()
