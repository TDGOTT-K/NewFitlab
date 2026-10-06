Status: source/compile/discovery only; native affected1 awaits explicit AO1 authorization.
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

Proposed command after review AND new authorization:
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
