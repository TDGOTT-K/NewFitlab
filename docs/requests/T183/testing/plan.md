# Independent warp stabilizer tests

This validation reuses the preserved T178 author and prepared oracle without a new checkout or reference copy.
Producer5's fixed source is c5fb55568374dcf7aa8666de93ff741189670f83, based on14c6de9e, including182family.
Independent test authoring started at70efa819 and was fixed at928e77c6 before source combination.
The tested combination is6f2a7fc17317690b4b0e0b7b18392cf05993c4c4. Its production files match c5fb exactly;
fixed178 comparators come from26a1a44. Integration Release build and all55 samples passed at that combination.

The expected path is the unmodified public Analyze/Compile/ExportGraph/EvaluateBase implementation in
frozen d45e7547f6daba2a9d94707ac30d85b2e60b59c8:src/NEngine.Core/Dogma/EveWarpStabilizer.cs,
with tests/NEngine.Tests/WarpStabilizerTests.cs providing the original natural10998/11640 examples.
The existing31-file fixture contains both types, effect8121/group315 and source6/73/669/105. Requests
derive from the original Rifter, replacing its items with one stabilizer and training the real3455 closure.
No calculated value, new Plan or Capture Observe is an expected result. Natural public success was executed
through both Analyze and Compile, ExportGraph and both EvaluateBase entry points.
Missing-source tests preserve separate frozen layers: Validate checks explicit6/73/669/105 and rejects
EVE_STABILIZER_ATTRIBUTE; subsequent unconditional Project can throw an overall public exception such
as STABILIZER_STRENGTH. Both public entry exceptions are retained without replacing native coverage
with the later Project error. Producer5 confirmed this distinction from the fixed frozen source.

Five own C# files under NativeFitting/WarpStabilizer use existing public APIs and read-only comparators:
StaticDataFixture, PropulsionFixture's mutation/skill helpers, PropulsionReference's byte/edge comparator,
PropulsionFormulaTests.GraphIdentity and ReferenceProjection.Roots. These helpers are fixed T178 objects.
Tests compare metadata/source-unit/value/state boundaries, inactive no-edge and active105->ship104/op2,
ordered edges/formulas/all exported roots in batches<=256, source/application/query identity and default Host.
All original/derived bytes and full public exceptions/outputs are queued for failures; success captures
require NENGINE_CAPTURE_SUCCESS=1. Ordinary log/TRX output is sufficient for successful runs.

The final55 samples retain the original50 and add four inactive unit gates plus the inactive modifier func gate.
They comprise9 natural,42 boundary and4 Host samples. Source/unit/value faults preserve public Project's
overall exception separately from the earlier native Validate result. Invalid metadata attributes reference
existing105, avoiding unrelated SDE missing-reference rejection. Hot-state priority uses frozen public discovery
and exact original state messages while preserving Analyze/Compile's overall EVE_STABILIZER_INPUT exception.
Host retains all five original queries and every returned frozen trace. Only unenumerated inactive ship104
uses the frozen public DogmaEvaluator. It is DefaultNotAllowed by default, with null value/bits; a separate
explicit AllowDeclaredDefault query matches its public bits. Every native coverage row and rejection source
is checked against its exact same-object canonical data, declaration, effect and typeDogma records.

Actual commands, log/TRX paths, counts, fixed identities and retained failures are in results.json.
Success runtime material is370723621 bytes of Store inputs/cache for55 cases; full captures remain optional.
The earlier62847fa stage full regression still has3 failed old1851 expectations, routed to reviewer2.
T183's local PASS does not replace that stage failure or claim product acceptance.
