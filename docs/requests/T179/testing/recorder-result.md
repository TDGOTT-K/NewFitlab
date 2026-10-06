# CloakingSkill diagnostic storage

Baseline: `6db76c71d9ab4c7839a957ad24767575711487ed`.
Fixed helper source: `6741628f839bb42253c6be9504bb35e7b7d4fb89`.
Actual final execution HEAD: `b5193b3fedaeeb98d977f115c97dea28ac2973c4`, same helper blobs.
Only the two CloakingSkill helper files change; production and existing tests/comparators are unchanged.

| Helper | Baseline blob | Fixed blob |
|---|---|---|
| Fixture | b907a1743316026d2030ea31704959ba35d33b32 | 28cf1f09365d82792075bf5d2c1902538970bc44 |
| Reference | bb303fcad056465f1123a3038f49179d1687c167 | 8ec9683499473883bab8757048936f8a304a90d0 |

Save always streams the existing strict converters into Stream.Null. Same-object, complete record-count,
position/pointer, SHA and bit converters run without consulting the capture switch. Ordered coverage,
graph, roots, source/plan identity and all original assertions remain in their existing test paths.
Recording uses the current xUnit test UniqueID because KeyValueStorage is shared across the pipeline.

Default passing tests omit diagnostic Data/index/identity/instances/application/public snapshots.
`NENGINE_CAPTURE_SUCCESS=1` requests those outputs. A real failing test persists full original and derived
inputs, manifest, request, complete admitted Data once, record index/identity, all previously validated
results and the xUnit failure state. Plans/records retain the original lossless links rather than expanding
Data repeatedly. Converter rejections additionally retain each rejected object once and its actual error;
their strict assertion is rethrown. The required public reference source.zip/store remains live input.
public-compile-failure.json remains immediate output because an original boundary assertion reads it.

The small recorder fact uses normal minimal-control admission. It checks equal-byte foreign Data/records
are rejected, default diagnostics are absent, and explicitly retains the caught control error with complete
input/Data/hash/index/pointers/raw rejected record. This is a recorder control, not a historical native FAIL.

Ordinary commands use existing SDK10.0.401/shared cache, ValidationSlot and Windows Job, 120 seconds each.
No snapshot, new checkout, provider packaging or input copy is performed by the runner.

| Original command | Actual source | Result | Seconds | Recorded output bytes |
|---|---|---|---:|---:|
| build-28f757e20f8b4a93afbcb78b0c9a97cc | 55536a5 | FAIL, two nullable errors | 12.860 | 2,520,400 |
| build-fe368d796739415eae074af948155ff3 | e057077 | PASS, zero warnings/errors | 7.266 | 10,006,564 |
| test-50f64d9b9fcb441b82369d9bb3019d55 | e057077 | 3 PASS / 1 FAIL / 0 skip | 13.860 | 16,816,300 |
| build-2e04b05a949946be8bc64bbf8bb7d6ca | 6741628 | PASS, zero warnings/errors | 7.406 | 9,228,396 |
| test-84f2ba7dc65e4e8485fd1f00e57d5b1e | b5193b3 | 4 PASS / 0 FAIL / 0 skip | 12.828 | 25,170,483 |

All receipts, logs and the original TRX remain under `recorder-runs/<command>/`. Source hashes before/after
match. All slots finished. Final cumulative counted output is 63,755,990 bytes plus final receipt/source text; build
accounting conservatively includes rewritten binaries, not merely net disk growth.

Each native invocation selected the original Natural_public_full_fitting_matches_all_roots_edges_sources
method (three samples) plus the new Minimal_admitted_control fact (one case). Its natural-single failure was
a recorder pipeline-key collision, not a production numerical mismatch. The two passed natural cases kept
only required reference inputs, 8,360,975 bytes each. The caught-error recorder control retained 78,115 bytes.
The original failed natural case has its pinned input/qualification and real TRX stack; its recorder was
cleared by the collision, so this run does not prove automatic failing-test retention.

AO1 explicitly authorized the same-four-case correction retry. It completed 4/4 on the fixed UniqueID helpers,
without another build because only the short runner changed. Launch free space was 27,019,649,024 bytes.
The runner now measures only its new output leaves and build-product metadata every 0.1 seconds. It can stop
the existing Windows Job at the cumulative 192 MiB guard, reserving 64 MiB below the 256 MiB total limit for
cancellation/drain and receipts; it also stops below 1 GiB free. Neither guard fired in this actual run.
Budget-monitor cancellation was not deliberately exercised. Actual output stayed below 256 MiB.

The three successful natural observations contain source.zip plus store only, 8,360,975 bytes each. No default
diagnostic Data/index/identity/instances/application/snapshot files are present. The recorder control retained
78,115 bytes of complete small input/Data/index/identity/link output and two rejected same-byte objects/errors.
This control explicitly calls RetainFailure; automatic After persistence on an actually failing test remains
source-reviewed rather than separately executed on the fixed pin. No historical native FAIL was fabricated.

Original T17932PASS is not rerun or attributed to this new pin. Two native invocations actually ran: the retained
e057077 3/4 failure and the authorized b5193b3 4/4 correction. No formal main changes or cleanup were performed.
T197 has only a conditional two-case capacity authorization after independent failure-storage review; its
native/store execution has not started and this delivery does not claim T197 results.
