"""Read retained 787 vectors, compare complete outputs/hashes, and summarize copies without benchmarking."""
import hashlib
import json
import math
from pathlib import Path
import sys


def stats(values):
    ordered = sorted(values)
    return "/".join(f"{ordered[i]:.4f}" for i in
                    (len(ordered) // 2, math.ceil(len(ordered) * .95) - 1, len(ordered) - 1))


def summarize(path):
    data = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    frequency = data["metadata"]["frequency"]
    print(path, "revision", data["metadata"]["revision"], "UTC", data["started"], data["ended"])
    print("outcomes", data["outcomes"], "failures", data["failures"], "pass", data["pass"])
    print("Measured harness timing-pass scope: post-warmup only; final harness gates every tick.")
    print("Recomputed full-horizon timing pass:",
          all(r["wallMs"] <= 1000 and r["scriptMs"] <= 800 for r in data["ticks"]))
    assert len(data["overhead"]) == 30
    print("empty timestamp/allocation observer ticks median/p95/max",
          stats([s["elapsedTicks"] for s in data["overhead"]]))
    for encode in (False, True):
        rows = [r for r in data["local"] if r["encode"] == encode]
        assert [r["i"] for r in rows] == list(range(30))
        print("local encode", encode, "n", len(rows), "ms",
              stats([r["elapsedTicks"] * 1000 / frequency for r in rows]), "bytes",
              stats([r["allocatedBytes"] for r in rows]))
    for burst in (False, True):
        rows = [r for r in data["ticks"] if r["burst"] == burst]
        assert [r["tick"] for r in rows] == list(range(1, 611 if burst else 41))
        assert all(r["start"] < r["end"] for r in rows)
        for label, selected in (("full-horizon", rows), ("post-warmup", [r for r in rows if r["tick"] > 10]),
                                ("focus", [r for r in rows if r["focus"]])):
            print("burst", burst, label, "n", len(selected))
            for key in ("wallMs", "scriptMs", "RunMs", "PublishMs", "kernelMs", "processAllocatedBytes",
                        "snapshotAllocatedBytes", "snapshotMs"):
                print(" ", key, stats([r[key] for r in selected]))
            violations = [(r["tick"], r["wallMs"], r["scriptMs"]) for r in selected
                          if r["wallMs"] > 1000 or r["scriptMs"] > 800]
            print(" violations", violations)
    assert not data["failures"], data["failures"]
    assert len(data["snapshots"]) == 10
    for snapshot in data["snapshots"]:
        assert hashlib.sha256(snapshot["text"].encode()).hexdigest() == snapshot["sha256"]
    return data


if __name__ == "__main__":
    baseline, changed = (summarize(p) for p in sys.argv[1:])
    assert [i["hash"] for i in baseline["inputs"]] == [i["hash"] for i in changed["inputs"]]
    assert baseline["snapshots"] == changed["snapshots"], "Complete canonical observation bytes/work differ"
    assert [(r["burst"], r["tick"], r["Hash"]) for r in baseline["ticks"]] == [
        (r["burst"], r["tick"], r["Hash"]) for r in changed["ticks"]], "World replay hashes differ"
    print("All input hashes, ten complete canonical owner strings/work populations and650world hashes match.")
    print("Visibility-derived work per publication:", [{k: v for k, v in s.items() if k != "text"}
                                                       for s in baseline["snapshots"]])
