# Frozen public effect1851 preflight

Actual public feasibility succeeded on unmodified frozen Core. Three request-only variants use original
SDE rows: single T2 launcher, no T2 launcher, and two T2 launchers. Each independently executed public
Analyze and Compile, ExportGraph, compiled EvaluateBase, and exported EvaluateBase. All have complete
static coverage, zero errors and zero warnings. Both analyses and both evaluated trace objects agree.

Actual effect1851 edge counts are 1, 0, 2. The no-target status is `resolved_no_targets`; successful targets
report `applied_static`. Source is `skill.20211`, attribute293; target is module attribute51, operation6,
PenaltyEligible=false, PenaltyGroup=`default`, Formula=null. Two edges occur in launcher1 then launcher2
order. The original charge209 and prerequisite levels3319=5/3324=5 are retained. Only selected module
type501 becomes2410 and skill20211=1 is added. No SDE rows are altered.

The actual source value293 is IEEE64 `c000000000000000` (-2). The T2 launcher cycle result is
`40bf020000000000`; its1851 step changes `40c1940000000000` to `40c13a0000000000`, penalty
`3ff0000000000000`. Full trace steps/dependencies/origins and analysis/graph fields are saved in the
original observation JSON; these are public observations, not expectations derived from new code.

Fixed fixture/input Git commit: `7b773d4286adf03bffe733a382cbabbea79738c1`.
Actual harness checkout HEAD: `165a820ac4cd802275182daaa066c7e24f5fb6f4` (unchanged).
Frozen source commit: `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`.
Original manifest SHA256: `7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646`.
Actual loaded Core DLL SHA256: `6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f`.
Actual loaded PDB SHA256: `e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852`.
MVID: `236ba53c-e223-43af-a570-0e34656a7f03`; SDK10.0.401; actual runtime.NET10.0.12.

Actual successful board probe `f5442aeb347046839160d4b3a322a196`: exit0, no timeout, 6.578s.
Public child: exit0, no timeout, 2.567s. Compiler and public child stdout/stderr are original binary files.
Original board result/output and finished resource receipt have byte-identical own copies under
`original-receipts/`. The complete successful run is `run-6703c77fa2d94ea38391145b735b6d9d/`.
`audit.json` verifies all31 original files, all original JSONL occurrences, raw ORACLE manifest members,
source pre/post, actual DLL/PDB identity, analyses and evaluated trace equality.
`delivery-index.json` lists actual bytes/SHA256 for every own artifact.

The initial probe `6a98b59349fd4cc396ea347a69d7eb4d` failed in the own Python receipt writer because
Path.with_suffix required a leading dot. Its compiler binary/streams and run remain preserved under
`run-59fa23ba81c84b1f97757f6a81e74d6c/`. That run did not execute the public reference; the compiler
exit was not durably recorded, so no compiler PASS is claimed for it. Only the own filename defect was
repaired before the successful probe.

The Store is a task-local merge of original fixture records, with identical duplicate occurrences
checked and the complete original bytes/occurrence inventory retained. Its archive has its own actual
SHA, honestly labeled subset provenance, not the official full SDE archive identity. No controlled SDE
variant was needed. Observation JSON follows public serializer annotations; numeric doubles use exact
16-digit IEEE64 strings. No formal capture, sealing, publication, differential acceptance or product
completion is claimed. Original175/176/174 proof trees and the pre-existing storage note are untouched.
