# T178 independent fixed test-source review

Static review: PASS for bounded source/scope inspection, not test execution or product acceptance.
Reviewer5 authored neither T178 production nor its tests. No native command was run for this review.

Reviewed test pin: `53f9a82e6cf17fa7d25a3eef7165d5697f8ba5d6`, base
`3ccbedbff2837b02625d25f5937d3890f9154d36`, tree
`a8742e4b193e44ec257e531cf9a022c205cb627e`.
Direct parent is `e4c3950b81427338daeda41930bf22731cb7bb80`, tree
`343ae30094b18f75500fe5ceec7b8ab7631720ec`. Its parent is
`4a381aef50c57faa4bfc065b44dc506c052ceffe`, tree `a276fdabeed0d64a4f9d322510a58b185b999674`.
The prior ca728 repair tree is
`5de3769245229d35177d0d070d7f5822b72f0c4d`; its earlier repair judgment remains static-only.
Production remains `34e412ef1cac74bbd6c47b1b3e1eaf16d594aeb1`.
Prior c8b tree `44e4895bc8fb98ca00da23d192cc0e1a17110fbd` was a static-only PASS, not compile PASS.
Round2 combination `bce9336dcb16b2d22a11e21172536b3de632f421` failed its actual build below.
Fixed objects, not a moving validation tree, determine this review.

## Scope and repaired finding

Base-to-test delta contains exactly37 paths: five assigned Propulsion C# files and32 own testing paths.
No production, shared helper, project, API, graph or main write appears. Original
`ecae067059f7ecbd98d0ac9d9787c3dfd57344a7` was read in full; its bounded increment to c8b changes
only `PropulsionReferenceTests.cs`. b97 adds actual native-module and four raw-source file identities,
plus the frozen PDB hash assertion; no original case/assertion is removed.

The b97 finding is preserved: `PropulsionReferenceTests.cs:76` was123 characters, exceeding120.
Repair c8b changes only that array's whitespace; whitespace-stripped full file content equals b97.
Original b97 and its0569 prepare remain historical evidence, not evidence for c8b.
Final editable file bounds, lines/max characters: Fixture213/119, Adapter219/118, Formula217/116,
Host145/118, Reference300/119, freeze-reference.py44/108. All satisfy400/120.

The actual round2 build receipt is
`D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/validation/T178-newfitlab-4/validation-round2/artifacts/probes/a039a4e752434ee9a88997ea221a1ae8/result.json`.
Its raw output records CS1061 at Reference:48 (internal expansion.InstancePlan unavailable to tests) and
CS1501 at Host:73 (nullable ValueBits lacks the formatting overload). Reported exit1/33.328s/zero warnings
and two own-test errors are preserved; no tests or production defect follow from that failure.

Direct c8b-to-ca728 fixed-object comparison contains exactly two one-line replacements in those two files.
Reference:48 now asserts `fixture.Plan` is the public owning `native.Plan.InstancePlan`, consistent with
Application:132 and the retained graph/query identity checks. It does not expose or directly assert the
internal expansion plan property; public expansion source/data/input identity assertions at :49-53 remain.
Host:73 formats `actual.ValueBits!.Value` only after :69 asserts Success and :70 asserts exact reference bits;
it neither substitutes a default nor relaxes the output comparison. Both match the actual existing types.
No case, assertion, original identity record, original copy or filter is removed; all other Git bytes are
unchanged. Final bounds above still hold. This is a static repair audit, not a successful ca728 compile.

## Host recorder repair increment

Actual old combination `64e1bbb28dcd9e3a7a6a3fe15b87a1dd6ea71045` Host probe
`fb9fc61cb7f6496c8684179a49a76eef` failed:2/6 passed,4 failed,0 skipped, exit1/no timeout53.625s.
Original receipt/raw log remain at
`D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/validation/T178-newfitlab-4/validation-round3/artifacts/probes/fb9fc61cb7f6496c8684179a49a76eef/`.
The directly inspected four failure stacks end at HostTests:26 -> Fixture.Write:207 ->
Reference.Serialize:290 -> generic ObjectDefaultConverter/collection/property writers and growing
Utf8JsonWriter buffers. This establishes recorder memory exhaustion; it does not establish a production
numeric defect, and no claim of an actual cyclic graph is needed. Reported old-pin Reference6/Formula4
passes remain old-pin evidence, not parts spliced into a4a381 overall PASS.

ca728-to-4a381 changes exactly HostTests plus own plan/verdict. Host:26-29 moves the existing two v1
Serialize calls before recording and writes their complete raw byte arrays to host-result.json and
host-explanation.json, retaining the existing identical .bin recordings. It eliminates the failing generic
reflection serialization of complete internal Host result objects; no exception swallowing or ignore-cycle,
field-trimming, surrogate graph, disabled assertion or increased tolerance is added.
The existing production34e output sources were inspected directly:
Ordinary/Output/EveOrdinaryStaticOutput.cs:8-24 uses explicit native/result/application/qualification
projections; EveOrdinaryStaticExplanationOutput.cs:8-22 uses that complete v1 result and the explicit sparse
explanation writer. OrdinaryProjection.cs uses identity references and ordered fields rather than passing
the shared InstancePlan.Data graph into generic reflection. Thus the removed problematic traversal is
absent on this code path; actual resource/runtime recovery still needs the new fixed tests.

Bytewise fixed-object comparison proves every Host Assert/Fact/Theory/InlineData line is identical and
all13 literal filter lines are identical. Four default Host cases plus specialization and priority cases
remain six; Host145/118 stays within400/120. All other four assigned C# files, freeze helper and original
reference copies are byte-identical. Fixture original31/manifests/derived bytes/full occurrences and
Reference:64-108 public failure/runtime identity recordings are retained. Reference:114-151 still checks
the complete agreed public graph/ordered edges/AST, full source definitions, all root bits and typed
query/explanation/source identity. Host:30-74 keeps complete v1 output, repeated serialization, result/
explanation equality, source Plan/Data references, coverage, complete edges, graph identity and strict roots/
units/origin/output bits. Host:78-103 retains177 and :106-140 retains diagnostic priority/noPlan/no graph.
No source blocker is found in this bounded 4a381 recorder repair. This is static-only; new fixed
prepare/build/Host-first and all other12 filters are required, with no overall PASS claimed here.

## Family state-priority and formatting increments

Actual round4 combination `80f5dd9693fc9cdf3a3354321b03f3d046b05585` Family probe
`817300cb4b1e463fa499b4b1bc781516` failed0/1, zero skipped, exit1/no timeout15.313s.
Directly read result.json/output.log and the wrong-effect439 case's public-analysis.json,
public-errors.json and derived-request.json. Analyze returned one MODULE_ACTIVE_NOT_APPLICABLE error,
message "Requested Active on a module with no declared activation effect.", InstanceId propulsion,
Details null. The independent public Compile threw EVE_COMPILE_COVERAGE. Active remains true;
the fixture replaces activation6731 with passive1851. Original helper-only EVE_PROPULSION_UNSUPPORTED
is preserved in its original control record, rather than substituted for full-fitting state precedence.
The raw receipt and failed assertion against actual MODULE_ACTIVE_NOT_APPLICABLE remain untouched.

4a381-to-e4c changes exactly AdapterTests plus own plan/verdict. Adapter:119-152, including eight selected
family rows and every request/SDE mutation, is byte-identical. All13 literal filters and the other four C#
blobs, freeze script and28 reference copies are unchanged. New :156-167 asserts independently observed
public first error, native failure category State, null Plan, complete diagnostic Message/InstanceId/Details,
the original module object and all its original type-source file/line/raw identities. Existing Coverage()
compares every public coverage row and validates TypeDogmaSource/EffectSource; the adapter-missing check
is retained on the separate source module/effect1851 coverage row. Compile failure is still checked against
the actual frozen public exception. Application's fixed source firstError/state assignment and later
firstError ??= coverage error confirm that these are distinct layers, not competing enum/error expectations.
No case, filter, source control, prerequisite, comparator, assertion or tolerance is removed.

Concrete e4c bound failure is preserved: Adapter:162 was121 characters. e4c-to-53f changes exactly one
C# file, splitting that assertion into two lines. Whitespace-stripped entire fixed file bytes equal e4c;
final219 lines/max118 satisfies400/120. No fixture or semantic change is present. This fixes the static
bound blocker; the reviewed53f is STATIC PASS only, with no new numeric/runtime success inferred.
Tester reports round4 all13 finished29/30 with this one Family failure and no skips; its old successes
are not spliced into a new53f PASS. Capacity closure and a new fixed combination's required all13
actual receipts remain pending. Capacity findings are in the adjacent recording-capacity review.

## Evidence and expectation independence

All28 original080 reference copies were checked against original Git objects, original physical files,
tester physical copies and tester committed bytes, including mode/blob/SHA indices. The fixed reference
pin is `080de430ab3d987d2c6cbe444e902235e8300cfb`; freeze-reference.py:18-44 enumerates the full
literal package, asserts original physical identity and preserves every byte. Its script, index, copies
and plan are unchanged from ecae to c8b. Original92 helper Compile observations and16 formula observations
remain distinct from full fitting. Original raw streams, failure,381-file pre/post identity maps and finished
slot `a4a330d6d37f4d44b38407f70c44bbe9` remain included; maps agree. This does not approve a capture.

Frozen raw d45 provenance, SDK10.0.401/.NET10.0.12 identity, Core SHA
`6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f` and PDB SHA
`e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852` remain bound.
ReferenceTests:64-108 observes new separate public Analyze/Compile, ExportGraph and both EvaluateBase
paths, complete original failure details and loaded identity; c8b:73-85 strengthens that identity record.
The existing project references the frozen Core DLL; this review did not rebuild or restore it.

Direct dependencies are the declared StaticDataFixture, InstanceFixture, EffectFixture,
FrozenFitReference record/root parser and ReferenceProjection.Roots. The latter performs strict root-bit
comparison. No new Plan or Capture generates expected values. Fixture:29-58 retains original31 manifest,
full source/derived bytes and occurrences; its controlled mutations are labeled. Fixture:180-197 imports
with exact archive-hash identity, rather than accepting a moving source or suppressing a failed assertion.

## Assertions and pending execution

All13 literal plan filters remain byte-identical: Reference, Formula, Host; attribute20/567/796/4/37/554/552;
family; units; nonempty declarations. Their actual methods remain present; ecae-to-c8b removes no tests or
assertions. AdapterTests:15-116 replays84 attribute observations through actual admission; :119-161
retains8 family observations; :165-208 covers first-error unit priority, inactive gate and nonempty
declarative behavior. Earlier JSON/nonfinite rejection is labeled as admission, not helper-equivalent success.

ReferenceTests:114-259 compares the complete successful public graph, ordered edges and source identities,
compound AST, separately retained full definitions, diagnostics/coverage, all roots in256-root batches,
exact bits, graph identity, query and explanation. Genuine public failures are retained. The six natural
full-fit samples are not claimed to pass merely because108 helper observations exist.
FormulaTests:17-69 consumes all16 recorded bits/refusals through the actual produced BoundFormula;
:72-98 checks final mass/speedFactor through the same full public comparison; :101-155 executes negative
comparators for operation, signed constant bits, references, argument order, RequirePositive and null.
HostTests:15-75 preserves default Scope6 graph/roots/output units; :78-103 retains1851; :106-140 checks
state/skill/capability order, null Plan and absent downstream graph/evaluation/explanation on failure.
No skipped tests, tolerance relaxation or warning conversion was found in the assigned source.

No further concrete source blocker was found in this bounded static audit. Actual fixed-combination
prepare/build/13 nonempty test receipts, committed-versus-physical binding and formal acceptance remain
separate obligations. Original worker HEAD0cb7 and dirty T176 composition bytes remain untouched;
this document is an own uncommitted review artifact, not a new test/source pin.
