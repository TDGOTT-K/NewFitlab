Status: affected1 executed under AO1 single-case grant; new e49 writer review prerequisite was missed.
Actual e49/b92ef331 is1PASS/5.969s/sourceSame; worker2 completed incremental post-review PASS.
This is after execution, not prior approval; the missed prerequisite remains explicitly recorded.
No further native launch. This success did not exercise writer quota/failure/guard/cancellation.
Natural-B/Host-first remain unstarted after Natural-A FAIL. Original proof c23a079 retains f287/7596
three PASS plus one FAIL; no result is replaced. Producer f8bb712 unchanged.

Test fix a6ecd6a6d6d965641f7d7db943dc7cf8e53a5299 modifies only NullifierTests.cs,
blob c50d37bc3422b725fbf426c3675d790113ec4e9c. Original ordered two requests
[ship1538/AllowDefault=false, ship1538/AllowDefault=true] now assert duplicate rejection at queries[1].
Each policy is separately admitted/evaluated, preserving original default status/bit/origin assertions
and adding exact request identity/index, Same Plan and completed-root assertions. Shared theory body
changes both types; proposed affected1 selects only failed58919. The58972 policy row remains untested
on this fix. Three already-passed natural theory entries are not repeated.

Frozen d45e7547 EveCompiledFit.ExportGraph uses analysis.Attributes unique keys, sorted ordinal;
EvaluateBase evaluates analysis keys and returns a key-indexed trace dictionary. Snapshot.EvaluateBase
explicitly rejects duplicate EvaluationKeys and reproduces full BaseTracesHash. DogmaEvaluator.Traces
returns the canonical key-sorted cache dictionary. There is no public ordered AllowDefault request
list or duplicate-to-request-position mapping here. Saved inactive public snapshot has220 unique keys,
omits ship/1538, and both unmodified public EvaluateBase outputs compared equal before this failure.
Native GraphAdmission rejects duplicate query.Key before graph planning. Accepted query order/index
is preserved; the planner maps only evaluable requests to roots. No production semantics changed.

Minimum build b98b7fef actual a6ecd6a: exit0/non-timeout/7.781s/zero warnings/errors/sourceSame;
new9449180B counted with all prior output and original48.6MB failure. Runner6afd0f1 adds only precise
affected-default expected1 selection (blob d9dceab0bd5ffb91149879a129dcdbced86ee50b).
Discovery4fe50c8d: exit0/3.063s/sourceSame, exactly the original inactive/default58919 name.
This is discovery, not test PASS. No unchanged C# rebuild is needed for the selector-only commit.

Exact single-case command used (no later group):
python docs/requests/T197/testing/run-next-batch.py test --group affected-default
One original case, readonly frozen store, no mutation/store/snapshot; success132B store-use plus
original log/TRX/result. Full public/roots/graph/bits/identity comparisons still execute.

Current conservative prior98680584B; remaining169754872B of original268435456B. Launch recomputes
prior including every original receipt. Prior+old128MiB failure+64MiB reserve exceeds quota.
Affected1 instead has64MiB sampled new-output guard+64MiB stop/drain/receipt reserve:
planned232898312B, headroom35537144B at this reading. Actual same-case capture was48598337B,
leaving18510527B below early guard; this observation is not a future capture-size guarantee.
Monitor runtime+run/logTRX+changed binobj every0.1s; new-output64MiB, cumulative192MiB, or free<1GiB
stops Job, whichever first. Commands<=120s/global256MiB unchanged. No original full files truncated.
Sampling/drain reserves are not a mathematical filesystem bound. Cancellation remains untested.
If interrupted, receipt marks failure_capture_may_be_incomplete; retain partial files and original
exception, never declare complete/PASS. Timeout/IO/capture error needs actual file inspection too.
No automatic retry, quota increase, cleanup, later group or full116 execution is permitted.

Current writer e49a56148f03f77ab443286658907d9fd79ae2bd routes raw/public and all recorded
objects through one shared LimitedStream budget, preserving the reviewed identity/link converters.
Affected selector sets NENGINE_T197_FAILURE_LIMIT_BYTES=67108864. Each buffer reserves quota
before disk write;64KiB is withheld for failure/capture-error/incomplete markers. Unconfigured runs
retain the original unlimited contract. Quota throws and preserves original test exception; partial
capture is explicitly marked incomplete, not converted to a complete snapshot or passing result.
This bounds normal capture writes, not arbitrary exception text, external logs or filesystem overhead.
Whole-output runtime monitor remains required. The threshold branch was not dynamically triggered.
Necessary e49 build cffd7686 exit0/8.015s/zero warnings/errors/sourceSame counted9456246B more.
The single-case launch ledger was108142781B; free26544799744B. Prior+64MiB+64MiB=242360509B,
leaving26074947B for logs/receipts within original256MiB, no new store planned or created.
Actual new4147B (readonly store-use132B, log/TRX4015B), cumulative108146928B excluding its own
result.json as in original receipt convention. Later launches must add that receipt's size too.
Stop reason null, monitor peak108146928B; slot7a7f6721 finished, no active command. Original FAIL kept.
Worker2 independently checked the e49 pre-write quota/exception/marker paths and original build,
result/TRX/finished slots after execution. No effect on successful assertions or return semantics was found.
The worker reported the missed prerequisite to AO1/2; post-review is not prior approval or dynamic
failure-quota/cancellation validation. Original failure and unstarted B/Host remain unchanged.

Source-only receipt follow-up checks capture-error.txt, timeout, cancellation and runner/execution
errors as possible incomplete capture, in addition to quota markers and monitor stop reasons.
Original b92 result is not rewritten or rerun. Normal capture buffers use pre-write quota;
failure.txt/capture-error.txt fallback writes use planned64KiB headroom but are not individually
quota-reserved. No claim of a strict pre-write cap over the entire run or arbitrary exception output.
