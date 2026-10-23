"""Offline verification of #799's single exact-PR789-final-head measurement; never runs a benchmark."""
import hashlib
import json
import math
from pathlib import Path
import sys


EXACT_HEAD = "ad5ad235da893d18d979a316db1d006011ac14c8"


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def distribution(rows, key):
    values = sorted(row[key] for row in rows)
    return "/".join(f"{values[i]:.4f}" for i in
                    (len(values) // 2, math.ceil(len(values) * .95) - 1, len(values) - 1))


def violations(rows):
    return [{key: row[key] for key in ("burst", "tick", "wallMs", "scriptMs")} for row in rows
            if not (row["wallMs"] <= 1000 and row["scriptMs"] <= 800)]


def main():
    root = Path(__file__).parent
    path = root / "final-head.json"
    data = load(path)
    historical = load(root.parent / "script-projection-787/B-corrected.json")
    print("raw_sha256", hashlib.sha256(path.read_bytes()).hexdigest())
    print("UTC", data["started"], data["ended"])
    print("metadata", json.dumps(data["metadata"], sort_keys=True))
    assert data["metadata"]["checkoutRevision"] == data["metadata"]["revision"] == EXACT_HEAD
    assert len(data["overhead"]) == 30
    assert len(data["local"]) == 60
    for encode in (False, True):
        rows = [r for r in data["local"] if r["encode"] == encode]
        assert [r["i"] for r in rows] == list(range(30))
    assert len(data["ticks"]) == 650
    assert len(data["outcomes"]) == 2
    assert len(data["inputs"]) == 3
    assert len(data["snapshots"]) == 10
    assert [r["hash"] for r in data["inputs"]] == [r["hash"] for r in historical["inputs"]]
    assert data["snapshots"] == historical["snapshots"], "Full owner strings/populations differ"
    assert [(r["burst"], r["tick"], r["Hash"]) for r in data["ticks"]] == [
        (r["burst"], r["tick"], r["Hash"]) for r in historical["ticks"]], "World hashes differ"
    for row in data["snapshots"]:
        assert hashlib.sha256(row["text"].encode()).hexdigest() == row["sha256"]
    print("All three input hashes, ten complete owner strings/populations and650world hashes match historical B.")
    for burst in (False, True):
        rows = [r for r in data["ticks"] if r["burst"] == burst]
        assert [r["tick"] for r in rows] == list(range(1, 611 if burst else 41))
        for row in rows:
            assert row["start"] < row["end"]
            assert all(math.isfinite(row[k]) and row[k] >= 0 for k in ("wallMs", "scriptMs"))
            expected_ms = (row["end"] - row["start"]) * 1000 / data["metadata"]["frequency"]
            assert math.isclose(row["wallMs"], expected_ms, rel_tol=1e-12)
            assert math.isclose(row["scriptMs"], row["RunMs"] + row["PublishMs"], rel_tol=1e-12)
            assert row["focus"] == (row["tick"] > 10 and (not burst or (row["tick"] - 11) % 20 == 0))
        warmups = [r for r in rows if r["tick"] <= 10]
        focus = [r for r in rows if r["focus"]]
        recharge = [r for r in rows if r["tick"] > 10 and not r["focus"]]
        assert len(warmups) == 10 and len(focus) == 30
        assert len(recharge) == (570 if burst else 0)
        groups = [("all", rows), ("warmup", warmups), ("focus", focus)]
        if recharge:
            groups.append(("recharge", recharge))
        for label, selected in groups:
            print("burst", burst, label, "n", len(selected), "median/p95/max ms",
                  "wall", distribution(selected, "wallMs"), "script", distribution(selected, "scriptMs"))
            for key in ("wallMs", "scriptMs"):
                peak = max(selected, key=lambda r: r[key])
                print(" peak", key, "tick", peak["tick"], "wall", peak["wallMs"], "script", peak["scriptMs"])
            print(" violations", json.dumps(violations(selected)))
        outcome = next(r for r in data["outcomes"] if r["burst"] == burst)
        assert outcome["focusCount"] == 30 and outcome["timeouts"] == 300
        assert outcome["shots"] > 0 and outcome["repairs"] > 0
        assert outcome["pass"] == (not violations(rows)), "Harness and offline timing result disagree"
    timing_pass = not violations(data["ticks"])
    print("failures", data["failures"], "outcomes", data["outcomes"])
    assert not data["failures"], "Raw run contains execution failures"
    assert data["pass"] == (timing_pass and all(r["pass"] for r in data["outcomes"]))
    print("ALL650TICK_GATE", "PASS" if timing_pass else "FAIL", "wall<=1000ms AND script<=800ms")
    print("HARNESS", "PASS" if data["pass"] else "FAIL", "no retries/discards; offline verification only")
    return 0 if data["pass"] else 1


if __name__ == "__main__":
    sys.exit(main())
