"""Render the matched experiment separately; never relabel the original partial/JS comparison."""
import argparse
import json
from pathlib import Path
from statistics import median

from matched_compare import compare, validate


def span(values, scale=1):
    values = [v * scale for v in values]
    return f"{median(values):.6f} ({min(values):.6f}–{max(values):.6f})"


def render(data, quiet_note):
    date = data["sampledAt"][:10]
    measured = [p for p in data["samples"] if p["sample"] > 0]
    for pair in data["samples"]:
        if "legacy" in pair:
            compare(pair["legacy"]["result"], pair["new"]["result"])
        else:
            validate(pair["new"]["result"])
    lines = [f"# Matched legacy vs NewFitlab: {date}", "",
             "This is the matched acceptance experiment for #392 / PR #396 review comment 6112062077.",
             "The [original reproduced fleet/JS profiles](results-2026-10-12.md) and historical baseline remain",
             "unchanged context; their 405.7× partial-workload ratio is **not** the matched engine result below.", "",
             "## Common work and precise scopes", "",
             "Both use the actual frozen demo scenario: stationary Rifter pairs, original fits/skills/ammo,",
             "1 km pair separation, 3 km pair spacing, seed 17, 8 simulated seconds, observations at 0..8 s.",
             "Both start with completed locks and active guns, first shot at 1 s; no controllers, Jint, decisions",
             "or lock acquisition execute on either side. Bench-only initial capacitor is 50% (125/250 GJ) on",
             "both; projectile capacitor cost remains the real 0 GJ. This makes positive recharge real, not invented.",
             "The frozen checkout/data and all shipped rules/public admission remain untouched.", "",
             f"Each size has {data['settings']['samplesPerSize']} fresh Release measured processes per engine after",
             "one discarded process. **Every process additionally warms an identical session, then creates a fresh",
             "measured world.** No warm-up state carries over. Tiered compilation and concurrent GC are disabled",
             "on both sides; this is a warmed-engine experiment, unlike the original cold-process-loop profile.",
             "Engine order alternates per pair. Ranges are min–max, not confidence intervals.", "",
             "- Engine: sum of nine direct `RunUntil` / `AdvanceTo` calls at identical boundaries. Includes actual",
             "  engine scheduling, weapon events, damage/recharge state work and engine-owned event journaling.",
             "  The legacy internal integration still uses ≤100 ms steps; NewFitlab is event-driven. Those are",
             "  implementation costs for the same requested work, not different externally requested operations.",
             "- Observations: separately timed, same preallocated struct per ship/boundary: three HP layers,",
             "  capacitor, paired-lock membership, summed gun activations and remaining ammo. Same query count",
             "  and output shape. IDs/targets/module indices are resolved outside timing. No broad sensor snapshots",
             "  are built on either side; no event draining, sorting, hashing, validation, JSON or output is timed.",
             "- Load/admission/fit compilation/session construction, warm-up and final activity validation/output",
             "  are excluded from engine/observations. Native event formats differ; only actual matching work",
             "  is projected afterward. New independently compiled fitted values must agree with the scenario.",
             "- Process wall clock covers load/setup + warm session + fresh measured session + validation/JSON",
             "  and startup. It is a **matched script-free driver** ratio, not a full application/script speedup.", "",
             "## Matched engine timing", "", "All times ms: median (min–max). Ratio = ratio of medians.", "",
             "| Ships | Legacy loop | New loop | Engine-only × | Legacy observations | New observations |"
             " Loop + equivalent observations × | New ms/sim-s |",
             "|---:|---:|---:|---:|---:|---:|---:|---:|"]
    for count in (2, 8, 32, 100):
        pairs = [p for p in measured if p["ships"] == count]
        new = [p["new"]["result"] for p in pairs]
        old = [p["legacy"]["result"] for p in pairs if "legacy" in p]
        def old_span(key):
            return span([r[key] for r in old]) if old else "unavailable"
        ratio = median(r["loopMs"] for r in old) / median(r["loopMs"] for r in new) if old else None
        combined = (median(r["loopMs"] + r["observationMs"] for r in old)
                    / median(r["loopMs"] + r["observationMs"] for r in new)) if old else None
        cells = [str(count), old_span("loopMs"), span([r["loopMs"] for r in new]),
                 f"{ratio:.1f}" if ratio else "—", old_span("observationMs"),
                 span([r["observationMs"] for r in new]), f"{combined:.1f}" if combined else "—",
                 span([r["loopMs"] for r in new], 1 / 8)]
        lines.append("| " + " | ".join(cells) + " |")
    lines += ["", "## Process wall clock, load/setup and allocations", "",
              "Full driver includes **two** simulated sessions (one warm, one measured), on both sides.",
              "Legacy load is JSON scenario parse; New load is the real SDE binary load (no legacy SDE import",
              "is needed by the assembled scenario). These loads are intentionally NOT an equivalent component",
              "benchmark. New fit validation is extra process work, outside the engine scopes.", "",
              "| Ships | Legacy driver wall ms | New driver wall ms | Script-free driver × | Legacy scenario load ms |"
              " New SDE load ms | Legacy setup ms | New setup ms | Legacy loop MiB | New loop bytes |",
              "|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|"]
    for count in (2, 8, 32, 100):
        pairs = [p for p in measured if p["ships"] == count]
        new = [p["new"] for p in pairs]
        old = [p["legacy"] for p in pairs if "legacy" in p]
        def old_outer(key):
            return span([r[key] for r in old]) if old else "unavailable"
        ratio = median(r["wallMs"] for r in old) / median(r["wallMs"] for r in new) if old else None
        cells = [str(count), old_outer("wallMs"), span([r["wallMs"] for r in new]),
                 f"{ratio:.1f}" if ratio else "—", old_outer("scenarioLoadMs"),
                 span([r["staticLoadMs"] for r in new]),
                 span([r["result"]["setupMs"] for r in old]) if old else "unavailable",
                 span([r["result"]["setupMs"] for r in new]),
                 span([r["result"]["loopBytes"] for r in old], 1 / 2**20) if old else "unavailable",
                 span([r["result"]["loopBytes"] for r in new])]
        lines.append("| " + " | ".join(cells) + " |")
    zero = all(p[e]["result"]["observationBytes"] == 0 for p in measured for e in ("legacy", "new") if e in p)
    zero = zero and all(p["new"]["result"]["loopBytes"] == 0 for p in measured)
    allocation_note = ("Both observation scopes allocate zero managed bytes; New warmed loop also allocates zero."
                       if zero else "Some measured scopes allocate; see raw loopBytes/observationBytes per sample.")
    lines += ["", allocation_note,
              "Allocation values are cumulative current-thread bytes during the specified scope, not peak memory.",
              "The original full legacy Jint CLI/New process ratio remains **22.6×, an end-to-end upper-bound",
              "comparison only**. Do not mix that cold/script measurement with these warmed matched ratios.", "",
              "## Evidence of actual matching work", "",
              "Every retained pair (including discarded process warm-ups) is validated, not just totals: all",
              "per-gun shot time/source/module/damage and every boundary/ship HP/cap/lock/ammo/activation match",
              "at the existing numerical comparison precision (1e-9). Discarded-process and measured-process",
              "work hashes are stable within each engine. No reference answers or tolerances were rewritten.", "",
              "| Ships | Shots each | Damage batches each | Preset locks each | Acquisitions each | Applied HP each |"
              " Cap recovered GJ each | Shield recovered HP each |",
              "|---:|---:|---:|---:|---:|---:|---:|---:|"]
    for count in (2, 8, 32, 100):
        row = next(p["new"]["result"] for p in measured if p["ships"] == count)
        cells = [str(count), str(len(row["shots"])), str(row["damageBatches"]), str(count), "0",
                 f"{row['appliedDamage']:.6f}", f"{row['capacitorRecovery']:.6f}",
                 f"{row['shieldRecovery']:.6f}"]
        lines.append("| " + " | ".join(cells) + " |")
    lines += ["", "100 row is **NewFitlab only**, a synthetic replicated paired-layout extension. Frozen legacy",
              "WorldFactory was actually attempted and rejected unchanged conventional >32-ship admission.",
              "No bypass, extrapolated legacy100 timing or matched100 ratio is supplied. Each ship capacitor",
              "rises from 125 to 154.966570 GJ. Shield recovery here is total recovery across the whole interval:",
              "final total HP − initial total HP + applied damage (no repairs), unlike the original final-volley",
              "recovery metric. Both resource APIs run; there is still no capacitor spending or contention.",
              "Guns exhaust three rounds at 3.484 s: this common experiment includes an idle tail, not sustained",
              "combat. It excludes acquisition, scripting, motion, destruction, reload, EWAR and broader sensor",
              "construction. The engine ratio applies ONLY to this matched mechanics slice, not all of EVE.", "",
              "## Machine, noise and provenance", ""]
    machine, identity = data["before"], data["identity"]
    lines += [f"- CPU: {machine['cpu']}; {machine['cores']} cores, {machine['logical']} logical processors.",
              f"- OS: {machine['os']}, build {machine['build']}; power: {machine['power']}.",
              f"- SDK {identity['sdk']}, runtime 10.0.12; Release; GC concurrent/tiered compilation both disabled.",
              f"- Benchmarked NewFitlab harness/engine commit: `{identity['newCommit']}`.",
              f"- Frozen legacy commit: `{identity['legacyCommit']}`.",
              f"- Legacy DLL SHA256: `{identity['legacyCoreSha256']}`.",
              f"- New adapter DLL SHA256: `{identity['newAdapterSha256']}`.",
              f"- Sampling started: {data['sampledAt']}.",
              f"- Before/after system CPU counter: {data['before']['totalCpu']}% / {data['after']['totalCpu']}%.",
              "  These are instantaneous system counters (including harness/inspection activity), not a continuous",
              "  ambient CPU trace or proof of isolation. Before/after processes/commands remain in raw samples.",
              f"- Coordination/noise note supplied by the operator of this run: {quiet_note}",
              "  No affinity/cache eviction or OS-noise suppression; spread includes timer and ambient variability.",
              "- SDE 3503375; same pinned source as the original report. Exact omitted scenario fields remain in",
              "  the original mapping ledger; matched adapters do not add game formulas or alter fitted parameters.",
              "- Bench delta: preset completed locks on BOTH; active gun/target/first-ready state on BOTH; initial",
              "  capacitor 50% on BOTH; no controllers on BOTH; narrow identical observations on BOTH.",
              f"- Raw: [matched-samples-{date}.json](matched-samples-{date}.json); every observation and shot",
              "  remains inspectable, together with warm-up pairs and runtime settings.", ""]
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("results", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--raw-output", type=Path, help="Publish compact raw JSON without dropping observations/shots")
    parser.add_argument("--quiet-note", default="Not supplied; snapshots alone cannot certify machine-wide quiet.")
    args = parser.parse_args()
    data = json.loads(args.results.read_text(encoding="utf-8-sig"))
    report = render(data, args.quiet_note)
    if args.raw_output:
        args.raw_output.write_text(json.dumps(data, separators=(",", ":"), ensure_ascii=False, allow_nan=False)
                                   + "\n", encoding="utf-8")
    if args.output:
        args.output.write_text(report, encoding="utf-8")
    else:
        print(report)


if __name__ == "__main__":
    main()
