# T196 first-case fixture repair

Original execution23c7c23/test36ba6fd/runner5432040 used prospective52abd scope. The preserved result
`first-runs/test-a6dadf41d9944d38a6e025b61d4efe58/result.json` is1executed/0PASS/1FAIL, exit1,
24.078s, no timeout or stop. Sources and binaries stayed identical. Runner PID11280/child32856 finished.
No native application or graph comparison was reached: frozen public Compile rejected EVE_COMPILE_COVERAGE.
Analyze reported skill.28164 requiring3413/4,3418/3,3402/4. Initial skill28164 was level5 but fixture
record supplementation recursively loaded those records with train:false without setting their pilot levels.
This is a fixture training defect, not evidence about producer Burst Validate behavior.

Repair authority is frozen d45 StaticBurstJammerTests.Fit: hull638/type580, supplied3427=5/28164=5,
then DroneCarrierTests.Train. That method starts from every supplied skill plus hull/items and recursively
trains actual nonzero prerequisite slots182/183/184/1285/1289/1290 to5. No arbitrary skill is added.
The independent raw closure below uses the original failure's same-SDE typeDogma records, not new dummy rows.
The producer's separate public probe uses its recorded Rifter seed/minimum-training request; that reference
is not byte-identical to the frozen direct test's all5 pilot. The repair matches the frozen direct test authority
and discloses this input distinction; it does not claim producer public request equality.

Expected pilot skills for the repaired existing580/638 direct-test fixture are all level5:
3327,3330,3334,3338,3402,3413,3418,3426,3427,28164,33092,33096.
Real chain:3427→3426;28164→3413/3418/3402;3418→3413;638→3338;
580→3427;3338→3327/33096;33096→3327/3334;3334→3327/33092;
33092→3330;3330→3327. Initial3427/28164 levels remain5. SkillLevel controls retain their explicitly
requested level while training their actual prerequisite chain. Deliberate skill rejection controls are unchanged.
Admit now asserts each actual skill280 fullbits/origin/SourceSame against the request, complete ordered declared
states for real instances, inactive skill states and the unchanged burst active/slot declaration. Existing
queries, fullroots/bits/AST/graph/source assertions, skill diagnostics and producer14f are not relaxed or edited.

Original failure leaf `runtime/c873c6fad51140c1afec87323e67080c` remains48,408,565B.
Read-only `check-first-failure.py` verified31 complete raw inputs/manifest SHA+GitBlob,6423 full ordered
Records once,6496 original source positions,15836 typed/Plan links with exact full-record/file SHA,
one full Data and one full fixture Plan linked to original request SHA. Actual and Host are precisely null.
No capture-error or incomplete marker exists. This exercised only admission/public-failure capture;
nonnull native application/Host multiPlan/quota/Job cancellation remain untested. The original runner
partial=true conservatively reflects its failed run; it is not rewritten after the bounded capture check.

Original new output48,421,399B/cumulative58,195,386B excludes its receipt; all original receipts, this
source repair and necessary minbuild output remain in the256MiB ledger. No cleanup, copy or reset is used.
Native cannot retry automatically. The existing first runner still binds old36ba build and refuses changed
source/retry; a prospective repaired exact1 scope and independent review must bind any later execution.
No other Natural, boundary, Host or controlled native scope is authorized.

Repaired fixture source is fixed at f4c27b1a5e09b2a8620db64eda036f2d3e40623b, Fixture Git blob
11ba8db and physical SHA256 0c95d80d94fd480d5a25d12859dd2e489c61470d93c9d22c330e898427b754c4.
Necessary ordinary minbuild `runs/build-natural-one-b303e9ce35d440a9b4c39d7e0df4fced/result.json`
completed exit0 in8.688s, zero warnings/errors, no timeout/stop and exact source-before/after equality.
Slot da3daddad1e8426d8f6e3c55a5d7ba97 is finished. This is compile evidence only; repaired native0.
Its changed-build charge9,647,226B plus the prior9,656,238B are retained. The ledger measured after its
own receipt is67,865,406B; adding64MiB shared run,64MiB stop and1MiB planning yields203,131,710B.
These figures precede later runner/metadata bytes; launch must recalculate them without resetting history.
