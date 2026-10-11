# Frozen legacy vs NewFitlab paired gunfight

Re-runnable tooling for [#392](https://github.com/TDGOTT-K/NewFitlab/issues/392), not a performance gate.
No combat implementation, CLI/MCP protocol, reference answer or tolerance is changed.

## Run

From the NewFitlab worktree, with Python 3.9+, PowerShell 7, Git, and the pinned .NET SDK available:

```powershell
./ne.ps1 data
$dotnet = 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe'
& $dotnet build tools/capture/legacy-bench -c Release -m:1 -p:RestoreLockedMode=true
python tools/capture/legacy-bench/run.py --prepare --work artifacts/legacy-bench-fresh
# Finish builds/tests and coordinate a quiet sampling window before this command:
python tools/capture/legacy-bench/run.py --work artifacts/legacy-bench-fresh
python tools/capture/legacy-bench/summarize.py artifacts/legacy-bench-fresh/samples-YYYYMMDD-HHMMSS/results.json
```

The last command accepts one exact results path (replace the timestamp with the printed directory).
`--legacy` and `--data` override the frozen checkout and its existing SDE JSONL index.
Preparation requires a fresh output directory and exports `d45e7547` with `git archive`.
It creates a SDK junction only inside that export, then runs the original `fleet-script-demo.ps1` there.
The legacy checkout is never built in or modified. Keep the ignored work directory for complete scenarios,
requests, mapping ledgers, profiles, checkpoints, damage accounting and event streams.

Sampling runs the original `fleet-phase-profile.ps1`: one discarded warm-up process and three profiled
Release processes for each of 2/8/32 ships. It attempts the same conventional 100-ship layout and records
the frozen runtime's admission rejection. It then runs NewFitlab at 2/8/32/100, each with one discarded
warm-up and three fresh processes. Both sides have concurrent GC disabled for allocation-counter stability.
No cache eviction occurs; each sample still pays fresh-process startup and JIT, including inside the loop.

The summary prints medians and min–max ranges. Profile spans are inclusive: subtract `controller.roundtrip`
once from `simulation.run`; worker time is already inside that wait and must not be subtracted again.
Worker stages remain in raw results. Allocations are managed cumulative bytes, not peak working set.

## What the converter does

`convert.py scenario.json request.json converted.json` reads the actual frozen assembler output.
It copies constant-valued combat attributes, defenses, ammo/reload supplies, ship identities, teams and
stationary positions; integer microseconds replace seconds. It preserves the explicit skill list with
unlisted skills at zero, Rifter 587, three 484 guns with 178 ammunition and the 520 gyrostabilizer.
The paired target is `ship{number ^ 1}`; pairs are 1 km apart and consecutive pairs are 3 km apart.
Changing workload families requires an explicit converter update, not guessing a mapping.

The standalone adapter loads the real static binary, independently compiles every fit and records any
differences in fitted HP, recharge, capacitor, signature, lock range and gun parameters. Combat consumes
the converted frozen numerical capabilities, just as captured combat fixtures do; static fitting is outside
the timed loop. `DelayedTurret` forwards genuine weapon events, delaying only the initial event to 1 s.
The legacy fitting-graph snapshots are not recreated or evaluated in the NewFitlab hot path.

Every unused top-level, ship and ability field is listed in the converted file's `mapping.unmappedFields`;
unused attribute constants and nested metadata omissions are recorded separately. The original scenario
is retained beside it. Notably, fitting-graph snapshots, legacy provenance, observation policies, inactive
EWAR/sensor/environment fields, target-count admission metadata, physical-motion references and null
future-mechanic settings have no NewFitlab projection in this stationary gunfight.
Use the converter's `--mapping-output ledger.json` to publish that exact omission ledger separately.

## Limits on comparability

- NewFitlab has **preset completed locks**, not fleet lock acquisition. It checks those real lock-table
  entries at each observation and on weapon activation. The frozen legacy run actually starts and completes
  locks. No NewFitlab acquisition events are invented; the summary reports zero acquired locks explicitly.
- NewFitlab runs no player JavaScript here. Its separate C10 runtime benchmark exists, but is not an
  integrated equivalent of `fleet-duelist.js`. Full legacy/new process ratios are only end-to-end upper bounds.
- Legacy `simulation.run - controller.roundtrip` retains legacy observation construction and other host
  work. The requested engine ratio compares that residual with NewFitlab `AdvanceTo` time, and is explicitly
  a partial-workload ratio. An additional observation-stripped residual and a NewFitlab loop-plus-observation
  ratio show sensitivity to this asymmetry; neither repairs the missing acquisition work.
- Legacy conventional scenarios are limited to 32 ships. The 100-ship NewFitlab extension copies the genuine
  two-ship scenario's fields and translates pairs without changing hulls, fits or combat values. Legacy 100
  is unavailable, not extrapolated. It is not a native-capital experiment.
- Guns cost **0 GJ** and capacitor starts full. Capacitor is genuinely read/recharged analytically but there
  is no depletion/payment or positive capacitor recovery to benchmark. Shield recovery after the final
  volley is positive and checked on both sides. This workload does not benchmark capacitor contention.
- Each gun has only three rounds; shots occur at 1, 2.242 and 3.484 seconds, then ammo failure stops firing.
  Eight simulated seconds therefore include substantial idle time. There is no reload, motion or destruction.
- NewFitlab loop allocation excludes event draining, observations, hashing, output, setup and SDE load.
  Process allocation is labelled `allocatedBytesBeforeOutput`, not a whole-lifetime/whole-process total.
  Fresh-process loop JIT can allocate; this is not the existing warmed zero-allocation performance gate.

Each run checks actual shot/damage counts, positive applied damage and shield recovery; the runner checks
identical per-engine state hashes across warmup and samples. Legacy event hashes are also retained.
The finite supported workload is not a claim of complete mechanics equivalence or a prediction of C10 gain.

## Verification

The solution includes this tool for normal zero-warning Release builds. Converter regression tests run via
the existing capture-import source checks. `./ne.ps1 ci` and `./ne.ps1 check` remain the required gates;
the paired benchmark is opt-in and does not replace them. Do not change gates or reference tolerances.

The [2026-10-12 measured report](results-2026-10-12.md) retains historical numbers alongside this reproduction.
