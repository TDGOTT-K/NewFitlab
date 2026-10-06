# T196 bounded natural verification

Fixture repaired test pin: `f4c27b1a5e09b2a8620db64eda036f2d3e40623b`.
Current precise Cloaking Reason mapping repair pin: `4d1b44a694bf42503e985525f7425853321cdcfa`.
Repaired singleton execution: `8e982e2063bd8cec94ab3c054ca871921ef1c670`; runner exact `4757197`.
Its effective repaironce card is `dd6b70cdb824ccaa00120bc8407a3908bbea52c3`.
Next-four execution: `65bcbbad5d8218163ce9738f82aadf30f0c1a726`; runner exact `7c089b88`.
Its effective scope is `281b791dede6f9841ec99746a1156bbf163a7835`.
Next-eight execution: `d5d31e7fd61310273c43d9b93a76f6793c743394`; runner exact `c2381851`.
Its effective scope is `a78eb19a875dd08f35cc7786f460cbbc11a852ff`.
Next-sixteen execution: `876c5d635a78003a3bdff89ad0cd1febe03e5184`; runner exact `995493aa`.
Its effective scope is `5e50219f8c12eaa9abccd6aeea6cc7ba5286a44a`.
Next-fifteen execution: `4fcd4d0dafb44ac1be001247573bd6d93aa8ec3a`; runner exact `8fc52193`.
Its effective scope is `911450d799407c19f2571b44b15866f5429c7bbf`.
Read-only producer: `14f47e0039ab96afe0b958cd202274b4b645b55b`.
Helper mode100644/blob131a5ac434f220d3d5426f981ae5f024f1f52d6b and spec
mode100644/blob4bc98424f1e73b971936d93c0f7278c239c8e5e7 match producer exactly.
Current Application/Dispatch add only later T197 Nullifier hooks relative to producer; no worker src edit.

Five dedicated mode100644 test blobs at fixture repair f4:

| File | Git blob |
| --- | --- |
| BurstJammerBoundaryTests.cs | c9d5059a8179e165c2dbd0124bb506d21b90b90e |
| BurstJammerComparisons.cs | d3ed40944aca7c1bc14b3eae8043b8521a8f1ea1 |
| BurstJammerFixture.cs | 11ba8db28646a127247cbfc634e21a78e9b4d413 |
| BurstJammerHostTests.cs | acdb593fcecb0ca18c0c82c0786b553f3a3db180 |
| BurstJammerTests.cs | 224d6a8291333ee13a9502eda2e7bc8de79739f9 |

Original receipts/logs are under `runs/`; every source-before/source-after map is identical.
All commands used the ordinary heavy queue, Windows Job, <=120s timeout and livefree>=1GiB.

| Receipt directory | Actual result |
| --- | --- |
| build-natural-one-97851909bd4d40029a6c6f6c21af68fb | build exit0, 7.203s, zero warnings/errors |
| discover-natural-9cdb246407a643278c802cd17833d9e2 | nonexecuting discovery50, 5.375s |
| discover-boundary-46cc65bb494645ddba4b5728a1506f71 | nonexecuting discovery66, 2.750s |
| discover-host-f4a15892b81e4b6591917c3bce7f458f | nonexecuting discovery14, 2.734s |
| discover-natural-one-9f0b34f9332b4eca9fd187fdd5f051ba | exact single-case discovery1, 2.672s |
| build-natural-one-b303e9ce35d440a9b4c39d7e0df4fced | repaired f4 build exit0, 8.688s, zero warnings/errors |
| ../repair-runs/discover-8cab384e87db40a5b84b85ff2b3da155 | nonexecuting repaired discovery1, 2.797s |

Initial pin15c22d8 build-de7b9ea796794a4db001760519e1594b failed6.984s with two compiler
errors from a nonexistent query method and dependent overload resolution. Its original log/receipt remains.
The corrected source uses the existing Evaluate method and retains the one-bit negative assertion.

Actual repaired singleton receipt is `repair-runs/test-e2d585fe89ff4e248ff9210d0076b387/result.json`.
The original Natural method executed type580/activeTrue/hotFalse/onlineTrue, hull638: strict TRX total,
executed and passed each1, every failure/skip/error counter0, exact singleton name, exit0 in5.703s.
Source and all five binary hashes are identical before/after; no timeout, stop, capture-error or incomplete marker.
Slot5be2382c805e4ac88db317142b577932 is finished; parent PID42316 and child49544.
Frozen public Compile/direct and exported EvaluateBase, native CompileExpanded plus Evaluate/Explain fullroots,
64bits,AST/edges,source identity and repaired skill280/declared-state assertions executed. Success emitted no
runtime diagnostic or store; frozen fullstore remained read-only.
The additional four/eight/sixteen/fifteen natural batches below passed independently. No boundary, controlled or Host native
case ran; these bounded results are not full candidate acceptance.

The original first attempt23c7/a6dadf41 remains1FAIL/24.078s, frozen skill coverage rejected before Native.
It supplemented28164 requirements without training them. The minimal repair follows frozen
StaticBurstJammerTests.Fit580/638 and DroneCarrierTests.Train's real12-skill closure to5, described in
`repair-plan.md`. No skill diagnostic, numerical comparison, query assertion or producer behavior was relaxed.
The original48,408,565B capture and raw receipt remain unchanged. Its31 inputs/6423Records/15836links
were independently checked; Actual and Host are null. That capture covers admission/public failure only.

Repair launch ledger was67,889,730B, free26,178,277,376B. New runtime0B + log631B + TRX3436B =4067B;
its receipt8653B is additional, yielding67,902,450B before this verdict update. Prior build charges19,303,464B,
all original failures, logs and receipts remain counted; later task-local documentation also counts at launch.
64MiB shared capture and sampled run guard,64MiB stop reserve and256MiB cumulative accounting were retained.
The1MiB receipt amount is planning, not a separate write cap; polling is not a mathematical global upper bound.
Success did not trigger shared quota, failure capture, timeout or Job cancellation. Nonnull ActualPlan/Host
multiPlan failure capture remains untested. Git can normalize CRLF logs/JSON; physical originals are retained.

The next-four receipt is `next-four-runs/test-811c799de15b4f5ab2f0daa5ef0be43a/result.json`.
Exact original rows `(type,active,hot,online)` with hull638 are `(580,false,false,true)`,
`(40694,true,false,true)`, `(40694,true,true,true)`, `(40694,false,false,false)`; the earlier passed580
active/cold/online row was excluded and its original receipt SHA stayed bound.
Strict TRX total/executed/passed4, every failure/skip/error counter0, exact four full names, exit0 in8.516s,
no timeout/stop/partial, source and all five binaries unchanged. Existing fullroot/64bit/AST/edge/source
identity/ordered-state assertions executed in all four rows; active burst coverage remains Outside/noedge,
inactive coverage remains Inactive/noedge. Slot1d594b07fbe0408898ff636a29bf6446 is finished/errornull,
parent PID49168/child15640. No build was repeated and no mutated store or success diagnostic was written.
Launch ledger67,933,415B/free26,190,917,632B; runtime0+log634+TRX8627=9261B, receipt11119B additional,
giving67,953,795B before this verdict/plan update. Sampled peak new bytes265 differs from final9261B
because final log/TRX writes are accounted after execution; guard/quota/cancellation did not trigger.
Next-eight receipt is `next-eight-runs/test-c5dfaa7293a94a8ab5d6eb1786ff8937/result.json`.
Original types2117 and5361, hull638, each ran all four states `(active,hot,online)`:
`(true,false,true)`, `(true,true,true)`, `(false,false,true)`, `(false,false,false)`.
Strict total/executed/passed8, every failure/skip/error counter0, exact eight full names, exit0 in11.266s,
no timeout/stop/partial; source and all five binaries unchanged. No earlier passed row was selected.
All existing fullroots/64bits/AST/edge/source/state assertions ran; no C# change or repeated build.
Slot5dde381aa1cb410aabd8711aa26d2b2b is finished/errornull, parent PID38424/child49384.
Launch ledger67,989,251B/free26,155,630,592B; runtime/store0+log635+TRX15535=16170B;
receipt13980B is additional, giving68,019,401B before verdict/plan updates. Sampled peak new bytes265
is distinct from final16170B; quota/guard/cancellation were not triggered and no failure capture ran.
Next-sixteen receipt is `next-sixteen-runs/test-be676eb5fa554041bfbde3e50df94e52/result.json`.
Original types5363/5365/20581/40690, hull638, each ran the same four original states as next-eight.
Strict total/executed/passed16, every failure/skip/error counter0, exact sixteen full names, exit0 in15.672s,
no timeout/stop/partial; source and all five binaries unchanged. All prior13 passed rows were excluded by
their preserved receipt SHA/fullnames. Fullroots/64bits/AST/edge/source/state assertions ran unchanged.
Slot445dcc253a014f749cec120d2a4f7e18 is finished/errornull, parent PID47148/child48980.
Launch ledger68,062,240B/free26,145,538,048B; runtime/store0+log638+TRX29378=30016B;
receipt19380B is additional, giving68,111,636B before metadata. Sampled peak new bytes30016;
guard/quota/failure capture/cancellation were not triggered. No C# changes or repeated build.
Next-fifteen receipt is `next-fifteen-runs/test-fcd403cc9bbc495ebcd7ef6708e7f6ad/result.json`.
Original types40691/40692/40693, hull638, each ran the same four original states as next-eight;
the other three rows were `(580,true,true,true)`, `(580,false,false,false)` and `(40694,false,false,true)`.
Strict total/executed/passed15, every failure/skip/error counter0, exact fifteen full names, exit0 in16.422s,
no timeout/stop/partial; source and all five binaries unchanged. Preserved SHA/fullname bindings excluded
all previous29 PASS rows; the disjoint union equals the original44-row Natural matrix. Fullroots/64bits/
AST/edges/source identity/declared-state assertions executed unchanged, without a C# edit or repeated build.
Slot e9148ceb03f64cd1ba90eca1b1f38cd9 is finished/errornull, parent PID15856/child40544.
Launch ledger68,156,234B/free26,114,359,296B; runtime/store0+log638+TRX27657=28,295B;
receipt19,074B is additional, yielding68,203,603B before verdict/plan metadata. Its physical SHA256 is
`86a7d8cf7f25aeeacca6412c9d98021063c26f21b2fa04c5548ba8a87a5dd09e`.
Peak sampled new bytes28,295; quota/guard/failure capture/cancellation were not triggered.
The repaironce and next-four/eight/sixteen/fifteen grants are consumed. Forty-four distinct Natural matrix rows
passed across separate original receipts; first FAIL remains. That matrix scope does not cover the six related
tests, Boundary66 or Host14; no full130 or candidate acceptance. No automatic retry or additional native scope.
Related-six execution `05ad95464a7f85c54c92f230fe96f8daf946a47f`, runner `39ef1752`, effective
`3410e6e763640647c0788958bd5d7c7efb9f350c`, stopped on the first failure. Receipt is
`related-six-runs/test-dbf08bbce41a4f6d989035e8db62dccc/result.json`: executed4, passed3, failed1,
zero skip, exit1/26.875s/non-timeout, source/five binaries unchanged. One-bit and direct skill1/5 passed;
hull22436 failed; Published-family and hull640 did not execute. Full six PASS is not established.
The original failure is CoverageRows line105 ordered Reason comparison at index54, skill.11579/effect848.
Readonly comparison of all87 ordered coverage rows found no source/effect/name/status/target-count
differences and only this Reason difference: frozen resolved_no_targets, target0, null Error and the exact
Cloaking scope text, versus the test's null mapping. Native succeeded with a nonnull actual Plan.
Frozen d45 EveFitting.cs:634-641 and the existing CloakingSkillChecks Reason mapping establish the omitted
imperative848 reason branch; no production difference is demonstrated by this failure.
Slot aadc446f88b74d9cbd6bbd8dbb7ed500 is finished/errornull, parent PID32288/child10956.
Launch ledger68,240,847B/free26,087,956,480B; failure runtime49,021,273B+log3954+TRX15202=49,040,429B;
receipt12,182B is additional, yielding117,293,458B before metadata. Capture runtime07ecde retains original
failure text, raw inputs/public, complete serialized Actual/non-null Plan/Data/Records links, and null Host;
no capture-error or incomplete marker occurred. Independent full restoration of this capture is not yet
verified. Partial=true records the failed/incomplete six-test batch; quota/guard/cancellation did not trigger.
Original44 matrix PASS and both failed rounds remain separate. No automatic retry or continuation;
the three related PASS must not repeat. Its two unexecuted related tests have separate receipts below;
Boundary/Host and T197 native remain held.
The exact comparer Reason repair recognizes type11579/category16/effect848/category0/exact name/empty
modifierInfo and AppliedStatic or ResolvedNoTargets, then returns the frozen scope text. Original fallback
and all ordered/identity/state/bit assertions remain. Only this C# file changed; production is read-only.
Minimum build `runs/build-natural-one-f3b09fbe1bba4989893ab948e86616f0/result.json` at4d passed
11.719s/exit0/zero warnings/errors/sourceSame, slotd63312350f7f4434bf3f7a299d3fb6a2 finished.
It adds8,888,082B changed-build charges and its raw log/receipt to the preserved ledger, yielding126,192,606B
before affected-runner/plan preparation. The task-local prepare runner used a16MiB incremental sampled
output guard and64MiB stop reserve; neither triggered. Admission and Core binaries are unchanged.
The repaired test DLL SHA is `17b566ca0128366f34b5a70eb7a6654156c698858ca3ddfd0d5e920a92bd76ae`.
The affected hull22436 singleton ran once after incremental review and forward effective
`2d422bfc9ac93cd028b6a5c0115442c31db750f2`. Actual execution is
`d7fc26a3613adcceb4914361bf407f27083fb955`, test4d/runner4f22; raw receipt is
`affected-hull-runs/test-005c4b43af3f41f48fcb4d1ef5447e3e/result.json`.
Strict TRX total/executed/passed1, all failure/skip/error counters0, exact original hull22436 name, exit0 in6.281s,
no timeout/stop/partial, source and five binaries unchanged. Full ordered coverage plus graph/rootbits/AST/
source identity and declared-state assertions now executed successfully; the original failed round remains FAIL.
Slot656c707b958945569a0f232c3e01c175 is finished/errornull, parent PID35980/child37276.
Launch ledger126,227,309B/free26,015,842,304B; runtime/store0+log638+TRX3306=3944B,
receipt10,517B additional, yielding126,241,770B before metadata. Physical receipt SHA256 is
`8a4d08c9ee21567858d14e88a28d36624cf69074729cc87f2b499b87d2b922eb`.
Peak sampled new bytes3944; capture quota/guard/failure/cancellation were not triggered. Original first and
related failure captures are unchanged. That affected round established forty-eight distinct Natural PASS;
the remaining Published-family and hull640 have since passed in the separate remaining-two round below.
The affected grant is consumed; no automatic retry, repeated PASS or additional native scope.
Remaining-two execution is `8c0415c665a6b6da4260f87e74f619c2bed54c9d`, test4d/runner2c70, forward effective
`faf33f6409f024d0b72b5827f8680c0395403881`. Receipt is
`remaining-two-runs/test-ef099ab7036f4f79a8adef79cbf5b982/result.json`.
Only the original Published-family Fact and hull640 case executed: strict TRX total/executed/passed2,
all failure/skip/error counters0, exact fullnames, exit0/9.391s, no timeout/stop/partial. Source and all five
binaries stayed identical to4d/f3b09. Original48 PASS receipts/fullnames and both original FAIL rounds were
bound and excluded. Family assertion and hull640 full ordered/graph/rootbits/AST/source/state comparisons ran.
Slot774cc067e8894a9da2482660d82534d2 is finished/errornull, parent PID45216/child35624.
Launch ledger126,288,624B/free26,012,340,224B; runtime/store0+log638+TRX4892=5530B,
receipt20,562B additional, yielding126,314,716B before metadata. Physical receipt SHA256 is
`f419ac0487173dcb4334d3d221af5894a8233818932c7ff335d8042cc33c19f3`.
Peak sampled new bytes5530; quota/guard/failure/cancellation were not triggered. The remaining-two grant is
consumed. Fifty distinct original Natural tests have PASS across separate repaired rounds; original first and
related partial FAIL/captures remain unchanged. This is not full130 at one pin or candidate acceptance.
Boundary66/Host14/T197 native/fullstage remain held; no automatic retry or additional command.
T197 B4/affected1/original failure/two capacity cases are preserved; Host/Metadata/Attribute stay held.
