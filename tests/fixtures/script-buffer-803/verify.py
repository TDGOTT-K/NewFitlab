"""Read-only verification of the predeclared #803 vectors; never executes benchmarks."""
import hashlib
import json
import math
from pathlib import Path
import statistics
import sys
import zipfile


def stats(values):
    ordered = sorted(values)
    return "/".join(f"{v:.4f}" for v in (
        statistics.median(ordered), ordered[math.ceil(len(ordered) * .95) - 1], ordered[-1]))


def read(root, name):
    if (root / name).exists():
        return (root / name).read_bytes()
    with zipfile.ZipFile(root / "raw.zip") as archive:
        return archive.read(name)


def summarize(raw):
    data = json.loads(raw)
    print("raw_sha256", hashlib.sha256(raw).hexdigest())
    print("UTC", data["started"], data["ended"], "metadata", data["metadata"])
    frequency = data["metadata"]["frequency"]
    print("setup", data["setup"])
    assert len(data["overhead"]) == 30
    print("observer_ticks", stats([r["elapsedTicks"] for r in data["overhead"]]))
    print("observer_bytes", stats([r["allocatedBytes"] for r in data["overhead"]]))
    for mode in ("publish", "text", "combined"):
        rows = [r for r in data["local"] if r["mode"] == mode]
        assert [r["i"] for r in rows] == list(range(-11, 30))
        for phase in ("first", "warmup", "measured"):
            selected = [r for r in rows if r["phase"] == phase]
            print("local", mode, phase, "n", len(selected), "ms",
                  stats([r["elapsedTicks"] * 1000 / frequency for r in selected]),
                  "bytes", stats([r["allocatedBytes"] for r in selected]))
    assert len(data["snapshots"]) == 10 and len(data["inputs"]) == 3
    for snapshot in data["snapshots"]:
        assert hashlib.sha256(snapshot["text"].encode()).hexdigest() == snapshot["sha256"]
        assert snapshot["canonicalEqual"] and snapshot["sha256"] == snapshot["canonicalSha256"]
    print("output_bytes", sum(len(s["text"].encode()) for s in data["snapshots"]))
    assert len(data["ticks"]) == 650
    all_gates = True
    for burst in (False, True):
        rows = [r for r in data["ticks"] if r["burst"] == burst]
        assert [r["tick"] for r in rows] == list(range(1, 611 if burst else 41))
        for row in rows:
            assert math.isclose(row["wallMs"], (row["end"] - row["start"]) * 1000 / frequency, rel_tol=1e-12)
            assert math.isclose(row["scriptMs"], row["RunMs"] + row["PublishMs"], rel_tol=1e-12)
        groups = [("all", rows), ("warmup", [r for r in rows if r["tick"] <= 10]),
                  ("postwarmup", [r for r in rows if r["tick"] > 10]),
                  ("focus", [r for r in rows if r["focus"]])]
        if burst:
            groups.append(("recharge", [r for r in rows if r["tick"] > 10 and not r["focus"]]))
        for label, selected in groups:
            print("burst", burst, label, "n", len(selected))
            for key in ("wallMs", "scriptMs", "RunMs", "PublishMs", "kernelMs", "processAllocatedBytes",
                        "snapshotAllocatedBytes", "snapshotMs"):
                print(key, stats([r[key] for r in selected]))
            violations = [(r["tick"], r["wallMs"], r["scriptMs"]) for r in selected
                          if r["wallMs"] > 1000 or r["scriptMs"] > 800]
            print("violations", violations)
            all_gates &= not violations
        outcome = next(r for r in data["outcomes"] if r["burst"] == burst)
        assert outcome["focusCount"] == 30 and outcome["timeouts"] == 300
        assert outcome["shots"] > 0 and outcome["repairs"] > 0
        assert outcome["pass"] == all(r["wallMs"] <= 1000 and r["scriptMs"] <= 800 for r in rows)
    print("outcomes", data["outcomes"], "failures", data["failures"], "pass", data["pass"])
    assert not data["failures"] and data["pass"] == all_gates
    return data


def main():
    root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent
    a, b = [summarize(read(root, name)) for name in ("A.json", "B.json")]
    for data, revision in zip((a, b), ("b7ec4ee5521202cebeb011cf72e096ab169a33e9",
                                     "350d3852ab14f4570daa6770e679959631b76e21")):
        assert data["metadata"]["revision"] == data["metadata"]["checkoutRevision"] == revision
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
