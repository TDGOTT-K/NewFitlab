# Handoff immutable-tree reuse proposal review

Decision: bounded design PASS, with two concrete implementation requirements below. Reusing complete
immutable Git-tree entries within one states operation can preserve original construction eligibility.
This is not fixed-code review, runtime evidence, timeout diagnosis or a60-second success promise.
Reviewer5 read the entire worker2 proposal and fixed direct source; no observer, profile, tool execution,
budget/check change, implementation, database write, main edit or source approval occurred.

Proposal physical SHA: `00c5634506ab1ee55e58a548f98da393ab921a1e61114554c9ec741394a4634c` at
worker2 `docs/requests/T900/handoff-reuse-proposal.md`. Fixed source is
`4d46b0601bfbee8b91b477a668333d7dd0d9461b`:

| Direct source | Mode | Blob |
| --- | --- | --- |
| scripts/workboard/integration.py | 100644 | e08bb7c8660d52b7c8e78d01f3f498f9cc2c6c08 |
| scripts/workboard/dependencies.py | 100644 | df9df49514df26d18902e46fc74dd047f0776176 |
| scripts/workboard/coordinator.py | 100644 | 099b0e5fbd36065bbacf520b6f70ae9166edad9c |

All three files were read completely. Bounded direct-call windows also cover model.git/contains/safe_path/
AssetDiscovery/fingerprint, store.accepted/ready, evidence.catalog/_inspect, SourceReads, work_options,
tools/check_handoff.py's catalog/packet/coordinator wiring and existing focused construction/read tests.
model370ff0a5afae1c66cacb928b39e878ab633017a6,
evidencee9e8e283c061a6217e91a4de9f0b07c9cb63cc70,
source_snapshot3bed71584ef09a30e0a312e294004c54d2d4b9e8 and
check_handoff5aa84bad64f339b1bcf75eee08f54614c4b8906c are explicitly unchanged dependencies.

## Why the local sharing boundary is sound

coordinator:38-40 computes acceptance before states; states:116-118 resolves each nonhistorical consumer.
resolve:71-110 independently reads dependency changes, acceptance/candidate rows and repair timestamps,
then snapshots the provider and tests the current checkout. integration:16-32 currently launches full
NUL-delimited ls-tree for every provider/HEAD/scope use, retaining mode/object/path entries. Repeating
that immutable tree enumeration is distinct from recomputing eligibility or reading current physical bytes.
The checked fixed plan indeed has6 nonhistorical consumers,81 consumes edges and52 distinct provider/
ordered-path sets; these are static declarations, not measured calls, cache hits or elapsed time.

An explicit context around only coordinator's one states call may own immutable full-tree tuples keyed
by checked resolved worktree root and a full commit freshly resolved from the caller's revision on every
tree lookup, including hits. Changed HEAD/ref selects a different key. Scope selection must still run for
each consumer and preserve the original literal paths, sorted mode/type/blob/gitlink/path entries and
missing-artifact checks. The cache may hold raw immutable entries only, not filtered pin results or a
mutable result list. Caller-owned output remains the original list shape. Standalone callers with no
context retain their original behavior, including existing supported revision forms and exception behavior.

| Observation | What must remain fresh |
| --- | --- |
| Provider revision and current HEAD | Resolve full commit at each contextual lookup; never retain symbolic-ref resolution |
| Tracked/index/worktree content | Original matches_checkout literal git diff against live HEAD on every consumer |
| Untracked consumed inputs | Original literal ls-files --others --exclude-standard on every consumer |
| Dependency eligibility | Original change/repair/acceptance/candidate SQL reads and reasons; no database-result cache |
| Source fingerprints | Original physical reads and existing catalog-local SourceReads lifetime only |
| Receipt artifacts | Every original _inspect artifact file read independently for every receipt, even failed/stale |

The context must close before ready/after_start/work_options and never be attached to Board, AssetDiscovery,
a module or another coordinator response. Passing context only through states/resolve/snapshot/
matches_checkout/tree_entries keeps model/evidence/source_snapshot and final closure/integration callers
outside the change. Existing Board.ready fallback resolves remain independent; do not expand scope to
optimize them. No SQLite transaction/lock should surround Git enumeration or physical file hashing.

The proposal's observed old68.559/45.138s catalog and2.5GB byte-read load cannot diagnose fixed4d46's
60.031s timeout/empty log. This review did not rerun or validate those historical timing observations.
The tree-only optimization cannot remove mandatory source or receipt byte reads, and gives no60s bound.

## Exact implementation points to settle in fixed code

1. Keep tuple storage private and immutable; return a fresh original sorted list after literal scope
   selection. Original snapshot and pin entries are lists. Replacing them with tuples changes Python
   comparisons against persisted lists and could incorrectly reject accepted artifacts; sharing a mutable
   list lets one consumer corrupt another. Preserve no-scope/empty-scope all-tree behavior, directory
   prefix boundaries and the explicit160000 gitlink directory-scope rule. Preserve absence/deletions.
2. Validate active lifetime and matching root outside the existing ValueError catches in resolve:100-104
   and matches_checkout:37-43, or use a separate programming-error type not caught there. Those catches
   intentionally translate missing provider artifacts into ordinary eligibility reasons. A wrong/expired
   context must be rejected explicitly, even for no-consumes/no-choices paths, rather than silently turned
   into dependency_artifacts or False. Check every use before looking in the tree map; check before enter,
   after close, exceptional close and reopen. Checked root means the worktree, not just shared Git dir.

These are implementable requirements, not a reason to add another observer or block independent work.
No other concrete proposal blocker was found. Worker2 owns the tool fix; reviewer5 reviews its fixed
source afterward and does not author or self-review that implementation.

## Minimal targeted proof required from the tool owner

Use real small Git repositories and the existing targeted tooling test harness; instrument existing
subprocess calls only to count/assert them while still executing real Git. No mock tree data can stand
in for correctness. No new performance observer is authorized here. Keep existing assertions and budgets.

- Multi-consumer reuse: distinct literal scope sets on one full commit yield every field/reason/pin equal
  to uncached states, with one full ls-tree per root/full commit but fresh rev-parse and live checks per
  contextual use. Mutating one returned list cannot affect later pins. Preserve default standalone calls.
- Moving identities: move HEAD and a provider symbolic ref between two uses inside one context; resolve
  again and observe changed mode/content/deletion/missing-artifact results. Also move to a different
  commit with the same tree and verify original artifact-eligibility semantics without freezing HEAD.
- Live worktree: after the first consumer, make tracked worktree and staged edits and add a literal
  untracked consumed file; the next consumer must reject while reusing the immutable tree. Include
  brackets/spaces/Unicode, slash-prefix neighbors and the existing Windows directory-casing regression.
  Keep --literal semantics and ignored/untracked behavior identical; do not substitute a name cache.
- Full tree identity: real mode-only100644/100755 changes via Git index mode, file deletion, symlink/
  gitlink entries where supported, exact-file and trailing-slash directory scopes, empty scopes and
  Unicode paths. Compare complete original entry bytes/order and snapshot missing-path failures.
- Root/lifetime: same full commit in two real worktrees sharing one common Git directory still rejects
  the wrong root. Before-enter/after-exit/reopen/exceptional-exit calls reject; a new context enumerates
  afresh. Include invalid-context resolve/matches_checkout branches with no provider choices so the
  ValueError catches cannot hide misuse. No eligibility/accepted/candidate/repair SQL answer is cached.
- Fresh source/evidence: two independent coordinator responses after equal-length, restored-mtime source
  corruption must retain source_changed/revalidation reasons; receipt artifact corruption must retain
  artifact_missing_or_changed for every affected receipt. Count each real physical artifact read,
  including two receipts sharing one artifact and unknown/failed/stale receipts. Standalone fingerprint/
  inspect and suite pre/post reads remain separate; retain test_read_snapshot, catalog_source_workers,
  asset_discovery_snapshot, construction_dependencies and literal-untracked coverage unchanged.

These are behavioral/call-count assertions, not elapsed-time promises. Final owner-run targeted tests,
current full tooling and unchanged handoff evidence at the integrated fixed head remain separate gates.
No eligible/current result, source hash, receipt bytes, database rows or context survives to another
operation. Original worker HEAD0cb7, dirty T176 composition and all production/failure proofs are preserved.
