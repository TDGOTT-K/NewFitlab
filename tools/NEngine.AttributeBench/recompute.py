"""Recompute every finite-pair distribution from retained chronological raw rows, without rerunning work."""
import json
import math
import re
import statistics
import sys
from collections import defaultdict
from pathlib import Path


def fields(line):
    return dict(re.findall(r"(\w+)=([^\s]+)", line))


def distribution(values):
    ordered = sorted(values)
    return {"n": len(values), "median": statistics.median(ordered),
            "p95": ordered[math.ceil(len(ordered) * .95) - 1], "max": ordered[-1]}


def exploratory(root):
    groups = defaultdict(list)
    for path in sorted(root.glob("*probe*.jsonl")):
        for line in path.read_text(encoding="utf-8").splitlines():
            row = json.loads(line)
            for metric in ("ms", "allocated"):
                if metric in row:
                    groups[(path.name, row["kind"], row.get("name", "observer"), metric)].append(row[metric])
    for path in sorted(root.glob("*scriptbench*.jsonl")):
        for line in path.read_text(encoding="utf-8").splitlines():
            row = fields(line)
            if "raw_tick" in row:
                for metric in ("wall_ms", "script_ms"):
                    groups[(path.name, row["scenario"], "measured", metric)].append(float(row[metric]))
    return {"/".join(key): distribution(values) for key, values in sorted(groups.items())}


def main(root):
    groups = defaultdict(list)
    parity = {}
    for variant in ("A", "B"):
        micro = [json.loads(line) for line in (root / f"{variant}-micro.log").read_text(encoding="utf-8").splitlines()]
        parity[variant] = [(x["name"], x["stage"], x["hash"]) for x in micro if x["kind"] == "parity"]
        for row in micro:
            kind = row["kind"]
            if kind not in ("build", "first-hash", "program-write", "state-hash", "observer", "retained"):
                continue
            name = row.get("name", "observer")
            scopes = ["all"]
            if kind in ("build", "first-hash"):
                scopes.append("first" if row["i"] == 0 else "subsequent")
            for scope in scopes:
                for metric in ("ms", "allocated", "payloadBytes"):
                    if metric in row:
                        groups[(variant, "micro", name, kind, scope, metric)].append(row[metric])
                if kind == "observer":
                    groups[(variant, "micro", name, kind, scope, "ticks")].append(row["end"] - row["start"])
        raw = (root / f"{variant}-endtoend.log").read_text(encoding="utf-8").splitlines()
        traces = []
        for path in sorted((root / f"{variant}-diagnostics").glob("benchmark-*.log")):
            traces.extend(path.read_text(encoding="utf-8").splitlines())
        for line in raw:
            f = fields(line)
            if "raw_tick" not in f:
                continue
            scenario = f["scenario"]
            tick = int(f["raw_tick"])
            scopes = ["measured"]
            if "10x20" in scenario or (tick - 11) % 20 == 0:
                scopes.append("focus")
            for scope in scopes:
                for key, value in f.items():
                    if key.endswith(("_ms", "_bytes")):
                        groups[(variant, "console", scenario, scope, key)].append(float(value))
        for line in traces:
            f = fields(line)
            if f.get("gate") != "scenario-tick" and f.get("diagnostic") != "run-spans":
                continue
            if f.get("diagnostic") not in ("phase", "run-spans") or "tick" not in f:
                continue
            scenario = f["scenario"]
            tick = int(f["tick"])
            scopes = ["all_including_warmup", "warmup" if tick <= 10 else "measured"]
            if tick > 10 and ("10x20" in scenario or (tick - 11) % 20 == 0):
                scopes.append("focus")
            metrics = {k: float(v) for k, v in f.items() if k.endswith(("_ms", "_bytes"))}
            if f["diagnostic"] == "run-spans" and f.get("status") == "CAPTURED":
                frequency = int(f["timestamp_frequency"])
                for name, start, end in (
                        ("setup_snapshot", "run_entered_at", "snapshot_done_at"),
                        ("parallel", "parallel_entered_at", "parallel_joined_at"),
                        ("results", "parallel_joined_at", "results_done_at")):
                    metrics[name + "_ms"] = (int(f[end]) - int(f[start])) * 1000 / frequency
            for scope in scopes:
                for key, value in metrics.items():
                    groups[(variant, "diagnostics", scenario, scope, key)].append(value)
    setup = json.loads((root / "setup.json").read_text(encoding="utf-8"))
    a = {x["name"]: x["sha256"] for x in setup["A"]}
    b = {x["name"]: x["sha256"] for x in setup["B"]}
    result = {"baseline": setup["baseline"], "changed": setup["changed"],
              "different_files": [k for k in sorted(a.keys() | b.keys()) if a.get(k) != b.get(k)],
              "historical_parity": parity["A"] == parity["B"],
              "distribution_definition": "median conventional; nearest-rank p95; no discarded samples",
              "exploratory_not_comparable_to_final_pair": exploratory(root.parent),
              "distributions": {"/".join(key): distribution(values) for key, values in sorted(groups.items())}}
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main(Path(sys.argv[1]))
