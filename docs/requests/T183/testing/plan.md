# Independent warp stabilizer tests

This author reuses the preserved T178 author and prepared oracle; no reference copy or native command is
started during authoring. The current base is the fixed T178 result commit70efa819. T183 production is
authored only by producer5 and will be consumed at its actual stopped commit before targeted validation.
Stage Release build/full .NET regression on reviewer2's stable main takes priority over T183 native tests.

The expected path is the unmodified public Analyze/Compile/ExportGraph/EvaluateBase implementation in
frozen d45e7547f6daba2a9d94707ac30d85b2e60b59c8:src/NEngine.Core/Dogma/EveWarpStabilizer.cs,
with tests/NEngine.Tests/WarpStabilizerTests.cs providing the original natural10998/11640 examples.
The existing31-file fixture contains both types, effect8121/group315 and source6/73/669/105. Requests
derive from the original Rifter, replacing its items with one stabilizer and training the real3455 closure.
No calculated value, new Plan or Capture Observe is an expected result. Natural public success is asserted
but has not yet been executed by these tests.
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

Proposed filters are FullyQualifiedName~WarpStabilizerTests, FullyQualifiedName~WarpStabilizerBoundaryTests
and FullyQualifiedName~WarpStabilizerHostTests. Compile and native results remain pending fixed production
and the prior stage regression; authoring is not a numeric PASS or product acceptance.
