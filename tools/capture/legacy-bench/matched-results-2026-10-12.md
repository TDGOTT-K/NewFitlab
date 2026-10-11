# Matched legacy vs NewFitlab: 2026-10-12

This is the matched acceptance experiment for #392 / PR #396 review comment 6112062077.
The [original reproduced fleet/JS profiles](results-2026-10-12.md) and historical baseline remain
unchanged context; their 405.7× partial-workload ratio is **not** the matched engine result below.

## Common work and precise scopes

Both use the actual frozen demo scenario: stationary Rifter pairs, original fits/skills/ammo,
1 km pair separation, 3 km pair spacing, seed 17, 8 simulated seconds, observations at 0..8 s.
Both start with completed locks and active guns, first shot at 1 s; no controllers, Jint, decisions
or lock acquisition execute on either side. Bench-only initial capacitor is 50% (125/250 GJ) on
both; projectile capacitor cost remains the real 0 GJ. This makes positive recharge real, not invented.
The frozen checkout/data and all shipped rules/public admission remain untouched.

Each size has 5 fresh Release measured processes per engine after
one discarded process. **Every process additionally warms an identical session, then creates a fresh
measured world.** No warm-up state carries over. Tiered compilation and concurrent GC are disabled
on both sides; this is a warmed-engine experiment, unlike the original cold-process-loop profile.
Engine order alternates per pair. Ranges are min–max, not confidence intervals.

- Engine: sum of nine direct `RunUntil` / `AdvanceTo` calls at identical boundaries. Includes actual
  engine scheduling, weapon events, damage/recharge state work and engine-owned event journaling.
  The legacy internal integration still uses ≤100 ms steps; NewFitlab is event-driven. Those are
  implementation costs for the same requested work, not different externally requested operations.
- Observations: separately timed, same preallocated struct per ship/boundary: three HP layers,
  capacitor, paired-lock membership, summed gun activations and remaining ammo. Same query count
  and output shape. IDs/targets/module indices are resolved outside timing. No broad sensor snapshots
  are built on either side; no event draining, sorting, hashing, validation, JSON or output is timed.
- Load/admission/fit compilation/session construction, warm-up and final activity validation/output
  are excluded from engine/observations. Native event formats differ; only actual matching work
  is projected afterward. New independently compiled fitted values must agree with the scenario.
- Process wall clock covers load/setup + warm session + fresh measured session + validation/JSON
  and startup. It is a **matched script-free driver** ratio, not a full application/script speedup.

## Matched engine timing

All times ms: median (min–max). Ratio = ratio of medians.

| Ships | Legacy loop | New loop | Engine-only × | Legacy observations | New observations | Loop + equivalent observations × | New ms/sim-s |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | 277.506600 (274.356300–289.402900) | 0.077600 (0.073800–0.182800) | 3576.1 | 0.006300 (0.005700–0.006900) | 0.001300 (0.001100–0.002200) | 3526.2 | 0.009700 (0.009225–0.022850) |
| 8 | 1172.358700 (1161.458900–1207.293800) | 0.278000 (0.246200–0.306300) | 4217.1 | 0.013000 (0.012000–0.014500) | 0.002800 (0.002600–0.003500) | 4164.7 | 0.034750 (0.030775–0.038288) |
| 32 | 5081.399100 (5015.881500–5111.182400) | 1.010900 (0.976400–1.099900) | 5026.6 | 0.034500 (0.032300–0.054800) | 0.008900 (0.008600–0.014900) | 4984.2 | 0.126363 (0.122050–0.137487) |
| 100 | unavailable | 3.192900 (3.112400–3.280000) | — | unavailable | 0.027400 (0.026300–0.031300) | — | 0.399113 (0.389050–0.410000) |

## Process wall clock, load/setup and allocations

Full driver includes **two** simulated sessions (one warm, one measured), on both sides.
Legacy load is JSON scenario parse; New load is the real SDE binary load (no legacy SDE import
is needed by the assembled scenario). These loads are intentionally NOT an equivalent component
benchmark. New fit validation is extra process work, outside the engine scopes.

| Ships | Legacy driver wall ms | New driver wall ms | Script-free driver × | Legacy scenario load ms | New SDE load ms | Legacy setup ms | New setup ms | Legacy loop MiB | New loop bytes |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | 1925.725000 (1913.935900–1952.277000) | 513.268300 (509.689400–514.776800) | 3.8 | 363.543000 (361.199100–376.647800) | 33.921300 (33.249800–35.298800) | 24.871300 (16.288100–31.473000) | 31.340800 (30.885600–31.834600) | 372.531342 (372.518867–372.531342) | 0.000000 (0.000000–0.000000) |
| 8 | 3823.751200 (3819.434000–3873.231600) | 533.021100 (529.884100–541.947700) | 7.2 | 373.407900 (371.293600–379.516500) | 34.350400 (33.753400–37.498400) | 78.477300 (75.548200–81.064300) | 32.963300 (32.500300–33.712900) | 1480.852692 (1480.852692–1481.489716) | 0.000000 (0.000000–0.000000) |
| 32 | 12152.740000 (11991.708600–12343.474900) | 544.595800 (540.504500–569.169300) | 22.3 | 414.742300 (406.428100–423.958300) | 35.127500 (33.888800–37.206000) | 262.919800 (253.867500–273.653900) | 0.311300 (0.295400–0.351000) | 5952.030281 (5952.010300–5952.055229) | 0.000000 (0.000000–0.000000) |
| 100 | unavailable | 633.966300 (630.557700–651.554600) | — | unavailable | 33.932700 (33.725900–34.879200) | unavailable | 0.761000 (0.681400–0.789600) | unavailable | 0.000000 (0.000000–0.000000) |

Both observation scopes allocate zero managed bytes; New warmed loop also allocates zero.
Allocation values are cumulative current-thread bytes during the specified scope, not peak memory.
The original full legacy Jint CLI/New process ratio remains **22.6×, an end-to-end upper-bound
comparison only**. Do not mix that cold/script measurement with these warmed matched ratios.

## Evidence of actual matching work

Every retained pair (including discarded process warm-ups) is validated, not just totals: all
per-gun shot time/source/module/damage and every boundary/ship HP/cap/lock/ammo/activation match
at the existing numerical comparison precision (1e-9). Discarded-process and measured-process
work hashes are stable within each engine. No reference answers or tolerances were rewritten.

| Ships | Shots each | Damage batches each | Preset locks each | Acquisitions each | Applied HP each | Cap recovered GJ each | Shield recovered HP each |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | 18 | 6 | 2 | 0 | 171.641018 | 59.933141 | 7.380205 |
| 8 | 72 | 24 | 8 | 0 | 686.460992 | 239.732562 | 29.288264 |
| 32 | 288 | 96 | 32 | 0 | 2676.821567 | 958.930248 | 114.344621 |
| 100 | 900 | 300 | 100 | 0 | 8442.232181 | 2996.657026 | 362.886468 |

100 row is **NewFitlab only**, a synthetic replicated paired-layout extension. Frozen legacy
WorldFactory was actually attempted and rejected unchanged conventional >32-ship admission.
No bypass, extrapolated legacy100 timing or matched100 ratio is supplied. Each ship capacitor
rises from 125 to 154.966570 GJ. Shield recovery here is total recovery across the whole interval:
final total HP − initial total HP + applied damage (no repairs), unlike the original final-volley
recovery metric. Both resource APIs run; there is still no capacitor spending or contention.
Guns exhaust three rounds at 3.484 s: this common experiment includes an idle tail, not sustained
combat. It excludes acquisition, scripting, motion, destruction, reload, EWAR and broader sensor
construction. The engine ratio applies ONLY to this matched mechanics slice, not all of EVE.

## Machine, noise and provenance

- CPU: 12th Gen Intel(R) Core(TM) i7-12700H; 14 cores, 20 logical processors.
- OS: Microsoft Windows 11 家庭中文版, build 22631; power: 电源方案 GUID: 27fa6203-3987-4dcc-918d-748559d549ec  (Performance).
- SDK 10.0.401, runtime 10.0.12; Release; GC concurrent/tiered compilation both disabled.
- Benchmarked NewFitlab harness/engine commit: `5240e70e57ec217a10a221bdf161da5b64a9c189`.
- Frozen legacy commit: `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`.
- Legacy DLL SHA256: `f5756ce2ae4123ca5a8dab17ad90396a8dd0c5df93467daab2aa3f2eae641b18`.
- New adapter DLL SHA256: `4399540271ea9363dcc25330fd5a29e65db34231cd0698c54aaf6ad8f42b63dd`.
- Sampling started: 2026-10-12T02:38:40.678612+08:00.
- Before/after system CPU counter: 5% / 3%.
  These are instantaneous system counters (including harness/inspection activity), not a continuous
  ambient CPU trace or proof of isolation. Before/after processes/commands remain in raw samples.
- Coordination/noise note supplied by the operator of this run: AO304 hold acknowledged via coordinator before timing and released after all samples. The prior self-hosted main CI and my builds finished first; final process inspection found no active dotnet build/test command. Existing MCP/stdio services and reusable MSBuild nodes remained. No unrelated jobs were killed. No continuous ambient trace or absolute isolation certification is claimed.
  No affinity/cache eviction or OS-noise suppression; spread includes timer and ambient variability.
- SDE 3503375; same pinned source as the original report. Exact omitted scenario fields remain in
  the original mapping ledger; matched adapters do not add game formulas or alter fitted parameters.
- Bench delta: preset completed locks on BOTH; active gun/target/first-ready state on BOTH; initial
  capacitor 50% on BOTH; no controllers on BOTH; narrow identical observations on BOTH.
- Raw: [matched-samples-2026-10-12.json](matched-samples-2026-10-12.json); every observation and shot
  remains inspectable, together with warm-up pairs and runtime settings.
