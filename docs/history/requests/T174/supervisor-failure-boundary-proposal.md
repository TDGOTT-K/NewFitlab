# T174 supervisor exception receipt

The narrow delta over 53377886 closes the runner-exception gap identified in independent
source-review-round16-boundary-patch.md. The unchanged shared Job runner can raise during launch,
wait, cancellation or cleanup. Task-local supervised now records that failure before rethrowing
the same original exception. It does not infer actual or supervisor completion from a partial target.

The failure supervisor receipt records original error/type, existing cleanup notes and exception
cause/context, with exit_code=null and timed_out=null. The combined diagnostic log is hashed if readable;
absent or unreadable bytes are explicitly unavailable with null size/SHA and observed existence/error.
The same raw-file observation records any existing actual target receipt without parsing or modifying it.
Missing actual receipt stays missing; existing actual stdout/stderr/log/receipt bytes are untouched.

A receipt-persistence failure adds its diagnostic to the original exception and rethrows that original
failure. It does not replace a launch/cleanup failure with a serialization failure or invent a saved
receipt. Returned runner results also persist their diagnostic observation before rejecting a missing
log or target, argv mismatch or completion mismatch. Existing binary capture, strict machine decoding,
SDK/compiler/locale/argv, Job ownership, resource gates and complete provenance checks are unchanged.

Exact non-launch evidence:

- `investigation/round16-supervisor-preparation/checks.json`, 23 passing groups, SHA
  `59e42e4c1ad993374092037d8c6123b0248dd740c4e305b7e049aebc76b7f42d`.
- `investigation/round16-supervisor-preparation/call-sites.json`, all seven flow source hashes and
  exact AST mappings, SHA `0191ccd9cb50232d1983e15311f8cbc0732499e360c19b57c0817a05749904a0`.
- `investigation/round16-supervisor-preparation/supervisor-failures/checks.json`, eight passing groups,
  SHA `f2f9474d2fda4c2459dc9857f6cac257ee95cd83b427e2ffd707b920b0d6dfe1`.

The eight added groups cover all four log-present/absent × target-present/absent runner-error cases,
returned missing target, exit mismatch, argv mismatch and failure to persist the exception receipt.
They assert exact exception identity/cleanup notes, honest unknown fields, log hashes or unavailable
fields, no invented target and byte-identical existing actual streams/receipts. All execute/subprocess
calls are mocked; the remaining fifteen groups retain complete boundary/encoding/timeout coverage.
No native collector/query/build/runtime proof was executed. Prior preparations and round11–15 failures
and bytes remain intact, including the finished round15 shared resource receipt.

Only task-local source_process.py, its non-launch checks and this proposal change. Independent fixed
static PASS and a separate AO slot grant precede any fresh generated/round16 and investigation/round16
source proof. Existing reviewed run must remain intact, with source_probe.SLOT bound by the supervisor.
Actual native selection/closure/versions/all loads/six Csc/raw Core/PE-PDB/runtime evidence and its
independent review remain prerequisites. Nine-case capture/seal and approval remain separately gated.
