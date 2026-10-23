"""Recompute retained encoder summaries without executing encoders or measurements.

Run: python tools/NEngine.ScriptBench/recompute_encoder.py tests/fixtures/observation-encoder-785/run.json
Compare once (from repository root, after Release ScriptBench build and pinned static import):
dotnet tools/NEngine.ScriptBench/bin/Release/net10.0/NEngine.ScriptBench.dll --observation-encoder-compare \
tests/fixtures/observation-encoder-785/input.json <NEW-output.json>
Existing outputs are never overwritten. An explicit new comparison is not run by this verifier or CI.
"""
from collections import defaultdict
import hashlib
import json
from pathlib import Path
import sys


def summaries(run):
    groups = defaultdict(list)
    for sample in run["samples"]:
        groups[sample["Owner"], sample["Encoder"]].append(sample)
    result = []
    for (owner, encoder), samples in groups.items():
        for field, unit in (("ElapsedTicks", "ticks"), ("AllocatedBytes", "bytes")):
            values = sorted(s[field] for s in samples)  # Copy; never mutate chronological samples.
            p95 = (len(values) * 95 + 99) // 100 - 1
            result.append(f"scenario={owner}/{encoder} phase=encoder n={len(values)} "
                          f"median_{unit}={values[len(values) // 2]} p95_{unit}={values[p95]} "
                          f"max_{unit}={values[-1]}")
    return result


def verify(run, fixture):
    assert run["schema"] == "observation-encoder-comparison-v1"
    assert hashlib.sha256(fixture.read_bytes()).hexdigest() == run["metadata"]["inputSha256"]
    inputs = {item["Owner"]: item for item in run["inputs"]}
    for item in inputs.values():
        assert hashlib.sha256(item["CanonicalText"].encode()).hexdigest() == item["OutputSha256"]
    encoders = ("ReplayJson.Text<ScriptSnapshot>", "ScriptObservationJson.Text")
    expected_order = [(owner, pair, encoder) for owner in ("red", "blue")
                      for pair in range(run["metadata"]["samplePairsPerOwner"]) for encoder in encoders]
    assert [(s["Owner"], s["Pair"], s["Encoder"]) for s in run["samples"]] == expected_order
    previous = -1
    for sequence, sample in enumerate(run["samples"]):
        assert sample["Sequence"] == sequence and sample["StartedAt"] >= previous
        previous = sample["StartedAt"]
        assert sample["ElapsedTicks"] >= 0 and sample["AllocatedBytes"] >= 0
        assert sample["Equal"] and sample["Error"] is None
        expected = inputs[sample["Owner"]]
        assert sample["OutputSha256"] == expected["OutputSha256"]
        assert sample["Utf8Bytes"] == len(expected["CanonicalText"].encode())
    lines = summaries(run)
    assert lines == run["summaries"].splitlines()
    assert run["passed"] and not run["failures"]
    return lines


if __name__ == "__main__":
    path = Path(sys.argv[1])
    print("\n".join(verify(json.loads(path.read_text(encoding="utf-8")), path.with_name("input.json"))))
    print("Retained chronological pairs, byte hashes, failures and copied summaries verified; no measurement run.")
