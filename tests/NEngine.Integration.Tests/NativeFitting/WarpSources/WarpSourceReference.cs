using System.Text;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

internal sealed record WarpSourceObserved(EveFitAnalysis? Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? Traces, Exception? AnalyzeFailure, Exception? CompileFailure,
    SdeStore Store);

internal static class WarpSourceReference
{
    internal static WarpSourceObserved Run(WarpSourceFixture fixture)
    {
        var core = typeof(EveFitting).Assembly;
        Assert.Equal("6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f",
            StaticDataFixture.Hash(File.ReadAllBytes(core.Location)));
        Assert.Equal("e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852",
            StaticDataFixture.Hash(File.ReadAllBytes(Path.ChangeExtension(core.Location, ".pdb"))));
        fixture.Save("public-identity.json", new { core.Location, core.FullName,
            mvid = core.ManifestModule.ModuleVersionId,
            runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            source = StaticDataFixture.Commit, argv = Environment.GetCommandLineArgs() });
        var store = fixture.Store(); var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(fixture.Input));
        EveFitAnalysis? analysis = null; Exception? analyzeFailure = null;
        try { analysis = new EveFitting(store, useAnalysisCache: false).Analyze(request); }
        catch (Exception error) { analyzeFailure = error; }
        EveCompiledFit? compiled = null; Exception? compileFailure = null;
        try { compiled = new EveFitting(store, useAnalysisCache: false).Compile(request); }
        catch (Exception error) { compileFailure = error; }
        fixture.Save("public-analyze-exception.json", PropulsionReference.Failure(analyzeFailure));
        fixture.Save("public-compile-exception.json", PropulsionReference.Failure(compileFailure));
        fixture.Save("public-analysis.json", analysis);
        fixture.Save("public-compile-analysis.json", compiled?.Analysis);
        var snapshot = compiled?.ExportGraph(); var traces = compiled?.EvaluateBase();
        var exported = snapshot?.EvaluateBase(snapshot.Source);
        fixture.Save("public-export.json", snapshot); fixture.Save("public-base.json", traces);
        fixture.Save("public-export-base.json", exported);
        if (compiled is not null)
        {
            Assert.Null(analyzeFailure); Assert.NotNull(analysis);
            Assert.Equal(PropulsionReference.Serialize(analysis), PropulsionReference.Serialize(compiled.Analysis));
            Assert.Equal(PropulsionReference.Serialize(traces), PropulsionReference.Serialize(exported));
        }
        return new(analysis, snapshot, traces, analyzeFailure, compileFailure, store);
    }

    internal static EveOrdinaryEffectResult Application(WarpSourceFixture fixture,
        WarpSourceObserved expected)
    {
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        var actual = Native(fixture);
        Assert.Equal(expected.Analysis.Coverage.Count, actual.Coverage.Count);
        for (var i = 0; i < actual.Coverage.Count; i++)
        {
            var left = expected.Analysis.Coverage[i]; var right = actual.Coverage[i];
            Assert.Equal(left.SourceId, right.SourceId); Assert.Equal(left.EffectId, right.EffectId);
            Assert.Equal(left.Name, right.Name); Assert.Equal(left.MatchedTargets, right.TargetCount);
            Assert.Equal(left.Status, Status(right.State));
            if (right.Error is not null) Assert.Equal(left.Reason, right.Error.Code);
            var module = fixture.Plan.Instances[right.InstanceOrdinal];
            var declared = fixture.Data.TypeDogma.Single(t => t.Record.Id == module.TypeId)
                .Effects[right.EffectOrdinal];
            Assert.Equal(module.TypeId, right.TypeId); Assert.Equal(module.GroupId, right.GroupId);
            Assert.Equal(module.CategoryId, right.CategoryId); Assert.Equal(module.Online, right.Online);
            Assert.Equal(module.Overheated, right.Overheated); Assert.Equal(declared.IsDefault, right.IsDefault);
            Assert.Equal(declared.EffectId, right.EffectId);
            Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == right.EffectId).Record, right.EffectSource);
            Assert.Same(fixture.Data.TypeDogma.Single(t => t.Record.Id == module.TypeId).Record,
                right.TypeDogmaSource);
        }
        if (expected.Snapshot is not { } snapshot)
        {
            Assert.IsType<EngineException>(expected.CompileFailure);
            Assert.Null(actual.Plan); Assert.NotNull(actual.Error);
            return actual;
        }
        Assert.Null(expected.CompileFailure); Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
        Assert.Same(fixture.Plan, actual.Plan.InstancePlan);
        var all = new List<string>();
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var admission = EveNativeGraphAdmission.CompileExpanded(fixture.Plan, fixture.Data,
                actual.Plan.Expansions, batch.Select(FrozenFitReference.Root).ToArray());
            Assert.Null(admission.Error); var query = Assert.IsType<AdmittedEveNativeQuery>(admission.Query);
            Assert.Same(fixture.Plan, query.InstancePlan);
            for (var i = 0; i < actual.Plan.Expansions.Count; i++)
                Assert.Same(actual.Plan.Expansions[i], query.Expansions[i]);
            PropulsionReference.Edges(snapshot.Graph.Modifiers, query.Expansions.SelectMany(e => e.Edges).ToArray());
            ReferenceProjection.Roots(new(expected.Analysis, snapshot, expected.Traces, null), query);
            Assert.Equal(PropulsionFormulaTests.GraphIdentity(query, snapshot), query.GraphSha256);
            var explanation = query.ExplainInitialEvaluation(); Assert.Same(query, explanation.Query);
            fixture.Save("native-root-batch-" + all.Count + ".json", new { query.Queries, query.GraphSha256,
                evaluation = query.Evaluate(), events = explanation.Events });
            Assert.Equal(query.Evaluate().Results.Select(r => (r.ValueBits, r.Status, r.Fault)),
                explanation.Evaluation.Results.Select(r => (r.ValueBits, r.Status, r.Fault)));
            all.AddRange(batch);
        }
        Assert.Equal(snapshot.EvaluationKeys, all);
        return actual;
    }

    internal static EveOrdinaryEffectResult Native(WarpSourceFixture fixture)
    {
        Assert.Null(fixture.Admission.Error); Assert.Null(fixture.Instances!.Error);
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(fixture.Plan, fixture.Data);
        fixture.Save("native-application.json", actual);
        Assert.Same(fixture.Data, fixture.Plan.Data); Assert.Same(fixture.Data.Attributes, fixture.Plan.Definitions);
        foreach (var (item, ordinal) in fixture.Plan.Instances.Select((item, i) => (item, i)))
        {
            if (item.TypeId != 0 && fixture.Data.TypeDogma.Any(t => t.Record.Id == item.TypeId)) continue;
            Assert.DoesNotContain(actual.Coverage, row => row.InstanceOrdinal == ordinal);
            if (item.TypeId == 0)
            {
                Assert.Null(item.TypeSource); Assert.Equal("pilot", item.Id);
                Assert.DoesNotContain(fixture.Plan.DeclaredStates, state => state.InstanceId == item.Id);
                continue;
            }
            Assert.DoesNotContain(fixture.Data.TypeDogma, t => t.Record.Id == item.TypeId);
            Assert.Same(fixture.Data.Types.Single(t => t.Record.Id == item.TypeId).Record, item.TypeSource);
            _ = DeclaredState(fixture, item);
            foreach (var definition in fixture.Data.Attributes)
            {
                var missing = fixture.Data.Attribute(item.TypeId, definition.Record.Id);
                Assert.Equal(EveAttributeValueStatus.ValueMissing, missing.Status);
                Assert.Null(missing.Value); Assert.Null(missing.Source);
                Assert.Equal(EveAttributeValueOrigin.None, missing.Origin);
                Assert.Equal(definition.UnitId, missing.UnitId);
                var fallback = fixture.Data.Attribute(item.TypeId, definition.Record.Id, allowDeclaredDefault: true);
                Assert.Equal(definition.DefaultValue.HasValue ? EveAttributeValueStatus.Available
                    : EveAttributeValueStatus.ValueMissing, fallback.Status);
                StaticDataFixture.Bits(definition.DefaultValue, fallback.Value);
                Assert.Equal(definition.UnitId, fallback.UnitId);
                Assert.Equal(definition.DefaultValue.HasValue ? EveAttributeValueOrigin.DeclaredDefault
                    : EveAttributeValueOrigin.None, fallback.Origin);
                Assert.Same(definition.DefaultValue.HasValue ? definition.Record : null, fallback.Source);
            }
        }
        var ordered = fixture.Plan.Instances.SelectMany((item, i) => fixture.Data.TypeDogma
            .Where(t => item.TypeId != 0 && t.Record.Id == item.TypeId)
            .SelectMany(t => t.Effects.Select((effect, j) => (i, j, effect.EffectId))));
        Assert.Equal(ordered, actual.Coverage.Select(c => (c.InstanceOrdinal, c.EffectOrdinal, c.EffectId)));
        foreach (var row in actual.Coverage)
        {
            var module = fixture.Plan.Instances[row.InstanceOrdinal];
            var dogma = fixture.Data.TypeDogma.Single(t => t.Record.Id == module.TypeId);
            var effect = fixture.Data.Effects.Single(e => e.Record.Id == row.EffectId);
            var declared = dogma.Effects[row.EffectOrdinal];
            Assert.Equal(module.Id, row.SourceId); Assert.Same(dogma.Record, row.TypeDogmaSource);
            Assert.Same(effect.Record, row.EffectSource);
            Assert.Equal(module.TypeId, row.TypeId); Assert.Equal(module.GroupId, row.GroupId);
            Assert.Equal(module.CategoryId, row.CategoryId); Assert.Equal(effect.Name, row.Name);
            Assert.Equal(module.Online, row.Online); Assert.Equal(module.Overheated, row.Overheated);
            Assert.Equal(declared.EffectId, row.EffectId); Assert.Equal(declared.IsDefault, row.IsDefault);
            Assert.Equal(effect.CategoryId, row.EffectCategoryId);
            var state = DeclaredState(fixture, module);
            if (state is null) Assert.Null(row.DeclaredState);
            else Assert.Same(state, row.DeclaredState);
            if (row.Error?.Declaration?.Source is { } source)
                Assert.Same(fixture.Data.Records.Single(r => r.Table == source.Table && r.Id == source.Id), source);
            if (row.EffectId is 39 or 5934 && row.Error is not null)
                Assert.NotNull(row.Error.Declaration!.Source);
        }
        return actual;
    }

    private static EveFitDeclaredState? DeclaredState(WarpSourceFixture fixture, EveFitInstance item)
    {
        var state = fixture.Plan.DeclaredStates.SingleOrDefault(s => s.InstanceId == item.Id);
        if (state is null) Assert.Contains(item.CategoryId, new[] { 6, 16 });
        else if (item.CategoryId is 6 or 16)
        {
            Assert.False(state.Active); Assert.Null(state.SlotIndex);
        }
        return state;
    }

    internal static void PublicRefusal(WarpSourceObserved expected, string code)
    {
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        Assert.False(expected.Analysis.StaticCoverageComplete);
        Assert.Empty(expected.Analysis.Warnings);
        Assert.Null(expected.Snapshot); Assert.Null(expected.Traces);
        var row = Assert.Single(expected.Analysis.Coverage,
            c => c.SourceId == "module.tackle" && c.EffectId is 39 or 5934);
        Assert.Equal("unsupported_static", row.Status); Assert.Equal(code, row.Reason);
        Assert.Null(row.MatchedTargets); Assert.Empty(expected.Analysis.WarpDisruption);
        var failure = Assert.IsType<EngineException>(expected.CompileFailure);
        Assert.Equal("EVE_COMPILE_COVERAGE", failure.Code);
        Assert.Equal("Only admitted, resource-valid fixed fitting graphs can be compiled.", failure.Message);
        Assert.Null(failure.Details); Assert.Null(failure.Issues);
    }

    internal static void PublicExceptions(WarpSourceObserved expected, string code, string message)
    {
        Assert.Null(expected.Analysis); Assert.Null(expected.Snapshot); Assert.Null(expected.Traces);
        foreach (var error in new[] { expected.AnalyzeFailure, expected.CompileFailure })
        {
            var failure = Assert.IsType<EngineException>(error);
            Assert.Equal(code, failure.Code); Assert.Equal(message, failure.Message);
            Assert.Null(failure.Details); Assert.Null(failure.Issues);
        }
    }

    private static string Status(EveOrdinaryEffectState state) => state switch
    {
        EveOrdinaryEffectState.ExternalSkillState => "external_skill_state",
        EveOrdinaryEffectState.InstallationMarker => "installation_marker",
        EveOrdinaryEffectState.InactiveState => "inactive_state",
        EveOrdinaryEffectState.OutsideStaticProjection => "outside_static_projection",
        EveOrdinaryEffectState.AppliedStatic => "applied_static",
        EveOrdinaryEffectState.ResolvedNoTargets => "resolved_no_targets",
        EveOrdinaryEffectState.Unsupported => "unsupported_static",
        _ => throw new InvalidOperationException(state.ToString())
    };
}
