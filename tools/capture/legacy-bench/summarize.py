"""Render measured samples, keeping overlapping legacy controller/worker spans separate."""
import argparse
import json
from pathlib import Path
from statistics import median


def legacy_metrics(sample):
    profiles = sample["profiles"]
    cli, = [p for p in profiles if p["role"] == "cli"]
    stages = cli["stages"]
    simulation, controller = stages["simulation.run"], stages["controller.roundtrip"]
    observation = stages["simulation.observation"]
    workers = [p for p in profiles if p["role"] == "worker"]
    if len(workers) != 2:
        raise ValueError("Expected two actual script workers")
    engine = simulation["milliseconds"] - controller["milliseconds"]
    core = engine - observation["milliseconds"]
    if core <= 0:
        raise ValueError("Invalid inclusive profile decomposition")
    allocated = simulation["allocatedBytes"] - controller["allocatedBytes"]
    return {"wallMs": sample["wallMs"], "simulationMs": simulation["milliseconds"],
            "controllerMs": controller["milliseconds"], "observationMs": observation["milliseconds"],
            "engineMs": engine, "coreMs": core, "engineAllocatedBytes": allocated,
            "managedMainAllocatedBytes": sum(p["stages"]["process.managed-main"]["allocatedBytes"]
                                             for p in profiles),
            "workerPrepareMs": sum(p["stages"]["worker.observation-prepare"]["milliseconds"] for p in workers),
            "workerStrategyMs": sum(p["stages"]["worker.strategy-and-output-encode"]["milliseconds"]
                                    for p in workers)}


def span(values, factor=1):
    values = [v * factor for v in values]
    return f"{median(values):.3f} ({min(values):.3f}–{max(values):.3f})"


def render(results):
    date = results.get("sampledAt", "2026-10-12")[:10]
    legacy = {count: [s for s in results["legacy"] if s["ships"] == count and s["sample"] > 0]
              for count in (2, 8, 32, 100)}
    new = {count: [s for s in results["new"] if s["ships"] == count and s["sample"] > 0]
           for count in (2, 8, 32, 100)}
    metrics = {count: [legacy_metrics(s) for s in samples] for count, samples in legacy.items()}
    lines = [f"# Legacy vs NewFitlab: {date}", "", "Measured paired stationary gunfights for #392.", "",
             "Original reproduction/context only. The [separate matched experiment](matched-results-2026-10-12.md)",
             "is the primary engine comparison; the measurements below are not relabelled as matched results.", "",
             "Three fresh Release processes after one discarded warm-up process per size/engine; ranges are min–max,",
             "not confidence intervals. Filesystem caches may be warm; per-process JIT is included. Both use",
             "`DOTNET_gcConcurrent=0`. Each run covers 8 simulated seconds at 1 s boundaries (plus t=0).", "",
             "**These are partial-workload ratios, not a complete-mechanics speedup.** Legacy actually acquires locks",
             "and runs Jint; NewFitlab presets completed locks and runs no script. The engine residual also retains",
             "legacy observation/host work. Full-process ratios are end-to-end upper bounds only, not engine speedup.",
             "See [README](README.md) for timing boundaries and the complete field-mapping policy.", "",
             "## Wall clock and loop", "", "All times in ms; cells are median (range).", "",
             "| Ships | Legacy full process | Legacy simulation.run | Legacy engine residual (b) | New full process |"
             " New loop | New loop + observations |",
             "|---:|---:|---:|---:|---:|---:|---:|"]
    for count in new:
        old, fresh = metrics[count], new[count]
        def old_span(key):
            return span([s[key] for s in old]) if old else "unavailable"
        lines.append(f"| {count} | {old_span('wallMs')} | {old_span('simulationMs')} | {old_span('engineMs')} | "
                     f"{span([s['wallMs'] for s in fresh])} | {span([s['loopMs'] for s in fresh])} | "
                     f"{span([s['loopMs'] + s['projectionMs'] for s in fresh])} |")
    lines += ["", "(b) = `simulation.run - controller.roundtrip`. Worker time overlaps the round-trip wait;",
              "it is not subtracted a second time. New loop is only `Simulation.AdvanceTo`; observations, event",
              "draining, hash, output, SDE load, fit compilation and scenario admission are outside it.", "",
              "## Ratios and per-simulated-second cost", "",
              "Ratios divide medians; they are not best-case sample combinations. All per-second times in ms/s.", "",
              "| Ships | Legacy (b)/sim-s | New loop/sim-s | (b)/new loop × |"
              " (b)/(new loop+observations) × | Observation-stripped legacy/new loop × | Full-process upper bound × |",
              "|---:|---:|---:|---:|---:|---:|---:|"]
    for count, fresh in new.items():
        old = metrics[count]
        if not old:
            lines.append(f"| {count} | unavailable | {span([s['loopMs'] / 8 for s in fresh])} | — | — | — | — |")
            continue
        engine, loop = median(s["engineMs"] for s in old), median(s["loopMs"] for s in fresh)
        projection = median(s["loopMs"] + s["projectionMs"] for s in fresh)
        core = median(s["coreMs"] for s in old)
        wall = median(s["wallMs"] for s in old) / median(s["wallMs"] for s in fresh)
        lines.append(f"| {count} | {span([s['engineMs'] / 8 for s in old])} | "
                     f"{span([s['loopMs'] / 8 for s in fresh])} | {engine / loop:.1f} | "
                     f"{engine / projection:.1f} | {core / loop:.1f} | {wall:.1f} |")
    lines += ["", "Observation-stripped residual = (b) minus `simulation.observation`. This additional diagnostic",
              "shows how much the observation mismatch inflates (b); it still includes legacy host bookkeeping",
              "and lock acquisition absent from NewFitlab. No ratio predicts future script-integrated performance.",
              "", "## Load, setup and allocations", "",
              "New load/setup times in ms; allocations in MiB except loop bytes. Cells are median (range).", "",
              "| Ships | New SDE load | New setup | New SDE MiB | New before-output MiB | New loop bytes |"
              " Legacy engine residual MiB | Legacy all managed-main MiB |",
              "|---:|---:|---:|---:|---:|---:|---:|---:|"]
    for count, fresh in new.items():
        old = metrics[count]
        cells = [str(count), span([s["staticLoadMs"] for s in fresh]), span([s["setupMs"] for s in fresh]),
                 span([s["staticAllocatedBytes"] for s in fresh], 1 / 2**20),
                 span([s["allocatedBytesBeforeOutput"] for s in fresh], 1 / 2**20),
                 span([s["loopAllocatedBytes"] for s in fresh])]
        cells += [span([s[k] for s in old], 1 / 2**20) if old else "unavailable"
                  for k in ("engineAllocatedBytes", "managedMainAllocatedBytes")]
        lines.append("| " + " | ".join(cells) + " |")
    lines += ["", "Legacy all managed-main sums disjoint CLI/worker root spans, not inclusive child stages.",
              "It excludes runtime startup/flush outside managed-main. New before-output allocation similarly",
              "excludes final hash/JSON/output/runtime startup, so neither is peak memory or a whole-lifetime total.",
              "New setup compiles every real fit and admits/constructs the converted combat session. Converted",
              "numerical capabilities drive combat; legacy fitting-graph snapshots are not recreated in its hot path.",
              "", "## Actual work", "",
              "Each row shows one deterministic measured sample; all warmup/sample state hashes match per engine.",
              "Counts/damage are checked after timing, not substitutes for running the combat modules.", "",
              "| Ships | Shots legacy/new | Damage batches legacy/new | Acquired/preset locks legacy/new |"
              " Applied HP legacy/new | Shield recovery legacy/new | New cap reads |",
              "|---:|---:|---:|---:|---:|---:|---:|"]
    for count, fresh in new.items():
        n, old = fresh[0], legacy[count]
        def pair(legacy_value, new_value):
            return f"{legacy_value if old else 'unavailable'}/{new_value}"
        o = old[0] if old else {}
        cells = [str(count), pair(o.get("counts", {}).get("TurretResolved"), n["counts"]["TurretResolved"]),
                 pair(o.get("counts", {}).get("LayeredDamageResolved"), n["counts"]["LayeredDamageResolved"]),
                 pair(o.get("counts", {}).get("LockCompleted"), f"0 acquired, {n['presetLocks']} preset"),
                 pair(f"{o.get('appliedDamage', 0):.6f}", f"{n['appliedDamage']:.6f}"),
                 pair(f"{o.get('shieldRecovery', 0):.6f}", f"{n['shieldRecovery']:.6f}"), str(n["capacitorReads"])]
        lines.append("| " + " | ".join(cells) + " |")
    lines += ["", "Rifter 587; three 484 guns with 178 ammo; 520 gyrostabilizer; the original explicit skills",
              "(others zero); 1 km pair separation and 3 km pair spacing; seed 17. Each gun fires at 1, 2.242 and",
              "3.484 s, then exhausts its three rounds. Automatic reload is off. All ships remain stationary/alive.",
              "The remaining horizon is partly idle, so these results are not a sustained-combat capacity estimate.",
              "Capacitor starts at 250 GJ and guns cost zero: both runs evaluate real analytic capacitor APIs but",
              "there is no capacitor depletion/payment/positive recovery. Positive shield recharge is demonstrated.",
              "NewFitlab reports zero acquired locks honestly; real lock-table checks accompany each observation",
              "and gun activation. Fitted-value differences are retained in the raw samples, not silently substituted."]
    if any(s["fitDifferences"] for fresh in new.values() for s in fresh):
        lines += ["", "WARNING: see raw `fitDifferences`; the compiled fit and frozen capabilities differ."]
    else:
        lines += ["", "No differences in the checked independently compiled fitted attributes for any measured ship."]
    lines += ["", "## Historical baseline and current reproduction", "",
              "Documented v0.68 (2026-09-15), 32 ships: full CLI 7.69–8.19 s; simulation.run 6.31–6.82 s;",
              "controller round-trips 3.26–3.44 s; observation prep 2.15–2.31 s; about 2.85 GiB allocated.",
              "Those are historical reported values, not the measurements in this table. The frozen checkout's",
              "d45e7547 includes later changes; today's reproduced figures above are kept alongside the old figures.",
              "The pinned SDE JSONL index available here is sde-mutation-index-002 (build 3503375), replacing the",
              "missing sde-fighter-index-001. No old/new sample is selected to match the historical range.", "",
              "| Ships | Controller roundtrip ms | Legacy observation ms | Worker preparation ms |"
              " Worker strategy/output ms |", "|---:|---:|---:|---:|---:|"]
    for count, samples in metrics.items():
        if samples:
            lines.append("| " + str(count) + " | " + " | ".join(span([s[k] for s in samples]) for k in
                         ("controllerMs", "observationMs", "workerPrepareMs", "workerStrategyMs")) + " |")
    if "legacy100Unavailable" in results:
        lines += ["", "Legacy 100 was actually attempted and rejected by unchanged admission:", "",
                  "```json", json.dumps(json.loads(results["legacy100Unavailable"]["error"]), indent=2), "```", "",
                  "NewFitlab 100 scales the genuine two-ship scenario by identity/reference renaming and pair",
                  "translation. No capital-field bypass, engine edit or extrapolated legacy timing is used."]
    identity, machine = results["identity"], results["machine"]
    lines += ["", "## Machine and provenance", "",
              f"- CPU: {machine['cpu']}; {machine['cores']} cores / {machine['logical']} logical processors.",
              f"- OS: {machine['os']}; build {machine['build']}.", f"- Power plan: {machine['power']}.",
              f"- SDK: {identity['sdk']}; runtime: {new[2][0]['runtime']}; Release, workstation GC.",
              f"- Legacy: `{identity['legacyCommit']}`; read-only checkout exported and built afresh.",
              f"- NewFitlab measured harness/engine: `{results['newCommit']}`.",
              "- SDE: 3503375; SHA256 `ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2`.",
              f"- Raw measured samples and profiles: [samples-{date}.json](samples-{date}.json).", "",
              f"- Exact representative omission ledger: [field-mapping-{date}.json](field-mapping-{date}.json).",
              "  Larger fleets repeat the same ship/ability fields with renamed identities.", "",
              "This report lives beside the harness because AGENTS.md forbids new docs Markdown. The converter",
              "records every unprojected scenario/ship/ability field and unused constant in each retained converted",
              "artifact, plus nested provenance/derived-field omissions. Those snapshots are not combat equivalence.",
              "The full discarded warmups, state/event hashes and process snapshots remain in the raw results.", ""]
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("results", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    result = render(json.loads(args.results.read_text(encoding="utf-8-sig")))
    if args.output:
        args.output.write_text(result, encoding="utf-8")
    else:
        print(result)


if __name__ == "__main__":
    main()
