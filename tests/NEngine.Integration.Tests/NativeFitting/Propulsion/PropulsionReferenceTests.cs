using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Propulsion;

public sealed class PropulsionReferenceTests
{
    [Theory]
    [InlineData(439, false, false)] [InlineData(439, true, false)] [InlineData(439, true, true)]
    [InlineData(434, false, false)] [InlineData(434, true, false)] [InlineData(434, true, true)]
    public void Natural_full_fitting_both_public_entries_preserve_actual_success_or_refusal(
        int type, bool active, bool overheated)
    {
        var files = new StaticDataFixture();
        using var fixture = new PropulsionFixture($"natural-{type}-{active}-{overheated}", files,
            PropulsionFixture.Natural(files, type, active, overheated));
        var expected = PropulsionReference.Run(fixture);
        Assert.NotNull(expected.Analysis); Assert.Null(expected.AnalyzeFailure);
        var native = PropulsionReference.Application(fixture, expected);
        var effect = type == 439 ? 6731 : 6730;
        var coverage = Assert.Single(native.Coverage, c => c.SourceId == "module.propulsion" && c.EffectId == effect);
        if (!active)
        {
            Assert.Equal(EveOrdinaryEffectState.InactiveState, coverage.State);
            if (native.Plan is { } inactive)
                Assert.DoesNotContain(inactive.Expansions, e => e.EffectId is 6730 or 6731);
            else Assert.NotNull(native.Error);
        }
        else if (expected.Snapshot is not null)
        {
            var expansion = Assert.Single(native.Plan!.Expansions,
                e => e.SourceId == "module.propulsion" && e.EffectId == effect);
            Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
            Assert.Equal(type == 439 ? 2 : 3, coverage.TargetCount);
            Assert.Equal(coverage.TargetCount, expansion.Edges.Count);
            Assert.Equal(new[] { "mass", "velocity" }.Concat(type == 434 ? ["signature"] : []),
                expansion.Edges.Select(e => e.Id[(e.Id.LastIndexOf('.') + 1)..]));
            Assert.Same(fixture.Plan, native.Plan.InstancePlan);
            Assert.Same(coverage.EffectSource, expansion.EffectSource);
            Assert.Equal(fixture.Plan.InputSha256, expansion.InputSha256);
            Assert.Equal(fixture.Data.Binding, expansion.Binding);
            Assert.Equal(fixture.Data.SubsetSha256, expansion.SubsetSha256);
            Assert.Equal(fixture.Data.SourceManifestSha256, expansion.SourceManifestSha256);
        }
        fixture.Complete();
    }
}

internal sealed record PropulsionObserved(EveFitAnalysis? Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? Traces, Exception? AnalyzeFailure, Exception? CompileFailure,
    IReadOnlyDictionary<int, DogmaAttribute> Definitions);

internal static class PropulsionReference
{
    internal static PropulsionObserved Run(PropulsionFixture fixture)
    {
        var store = fixture.Store();
        var core = typeof(EveFitting).Assembly;
        fixture.Write("runtime-identity.json", new { rawSource = StaticDataFixture.Commit,
            rawManifestSha256 = StaticDataFixture.Hash(File.ReadAllBytes(
                Path.Combine(StaticDataFixture.Root, "oracle/raw/ORACLE.json"))),
            runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            process = Environment.ProcessPath, argv = Environment.GetCommandLineArgs(), core = Identity(core),
            assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).Select(Identity).ToArray(),
            nativeModules = System.Diagnostics.Process.GetCurrentProcess().Modules
                .Cast<System.Diagnostics.ProcessModule>().Select(m => FileIdentity(m.FileName)).ToArray(),
            sourceFiles = new[]
            {
                "Dogma/EvePropulsion.cs", "Dogma/EveFitting.cs", "Dogma/DogmaGraph.cs", "Attributes.cs"
            }
                .Select(p => FileIdentity(Path.Combine(StaticDataFixture.Root, "oracle/raw/src/src/NEngine.Core", p)))
                .ToArray() });
        Assert.Equal("6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f",
            StaticDataFixture.Hash(File.ReadAllBytes(core.Location)));
        Assert.Equal("e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852",
            StaticDataFixture.Hash(File.ReadAllBytes(Path.ChangeExtension(core.Location, ".pdb"))));
        EveFitAnalysis? analysis = null; EveCompiledFit? compiled = null;
        Exception? analyzeFailure = null; Exception? compileFailure = null;
        try { analysis = new EveFitting(store, useAnalysisCache: false).Analyze(Request(fixture)); }
        catch (Exception error) { analyzeFailure = error; }
        try { compiled = new EveFitting(store, useAnalysisCache: false).Compile(Request(fixture)); }
        catch (Exception error) { compileFailure = error; }
        var snapshot = compiled?.ExportGraph(); var traces = compiled?.EvaluateBase();
        var exported = snapshot?.EvaluateBase(snapshot.Source);
        fixture.Write("public-analysis.json", analysis);
        fixture.Write("public-compile-analysis.json", compiled?.Analysis);
        fixture.Write("public-export-graph.json", snapshot); fixture.Write("public-base-traces.json", traces);
        fixture.Write("public-exported-base-traces.json", exported);
        fixture.Write("public-errors.json", new { Analyze = Failure(analyzeFailure), Compile = Failure(compileFailure),
            publicAnalyzeExecuted = true, publicCompileExecuted = true });
        var definitions = EveDogmaAttributes.Load(store);
        fixture.Write("full-source-definitions.json", definitions);
        if (compiled is not null)
        {
            Assert.Null(analyzeFailure); Assert.Null(compileFailure);
            Assert.Equal(Serialize(analysis), Serialize(compiled.Analysis));
            Assert.Equal(Serialize(traces), Serialize(exported));
        }
        return new(analysis, snapshot, traces, analyzeFailure, compileFailure, definitions);
    }

    private static EveFitRequest Request(PropulsionFixture fixture)
        => Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(fixture.Input));

    internal static EveOrdinaryEffectResult Application(PropulsionFixture fixture, PropulsionObserved expected)
    {
        Assert.Null(fixture.Admission.Error); Assert.Null(fixture.Instances!.Error);
        var actual = EveOrdinaryEffectApplication.CompileWithInstallation(fixture.Plan, fixture.Data);
        fixture.Write("native-application.json", actual);
        if (expected.Analysis is { } analysis) Coverage(fixture, analysis, actual);
        if (expected.Snapshot is not { } snapshot)
        {
            Assert.NotNull(expected.CompileFailure);
            if (expected.Analysis is { StaticCoverageComplete: true, Errors.Count: 0 } resourceOnly)
            {
                Assert.Contains(resourceOnly.Warnings, warning => warning.Code == "RESOURCE_EXCEEDED");
                Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
            }
            else { Assert.Null(actual.Plan); Assert.NotNull(actual.Error); }
            return actual;
        }
        Assert.Null(actual.Error); var plan = Assert.IsType<EveOrdinaryEffectPlan>(actual.Plan);
        Assert.Same(fixture.Plan, plan.InstancePlan); Instances(fixture, expected);
        var all = new List<string>();
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var query = Query(plan, batch.Select(FrozenFitReference.Root).ToArray());
            Edges(snapshot.Graph.Modifiers, query.Expansions.SelectMany(e => e.Edges).ToArray());
            ReferenceProjection.Roots(new(expected.Analysis!, snapshot, expected.Traces, null), query);
            Assert.Equal(PropulsionFormulaTests.GraphIdentity(query, snapshot), query.GraphSha256);
            var explanation = query.ExplainInitialEvaluation(); Assert.Same(query, explanation.Query);
            Assert.Equal(query.Evaluate().Results.Select(r => (r.ValueBits, r.Status, r.Fault)),
                explanation.Evaluation.Results.Select(r => (r.ValueBits, r.Status, r.Fault)));
            foreach (var action in explanation.Events.Where(e => e.Modifier is not null))
            {
                var source = action.Modifier!;
                Assert.Same(query.Expansions[source.SelectionIndex].EffectSource, source.EffectSource);
                Assert.Contains(source.Edge, query.Expansions[source.SelectionIndex].Edges);
            }
            all.AddRange(batch);
        }
        Assert.Equal(snapshot.EvaluationKeys, all);
        var suffix = plan.Expansions.SkipWhile(e => e.EffectId != 16).ToArray();
        Assert.All(suffix, e => Assert.Contains(e.EffectId, new[] { 16, 763 }));
        return actual;
    }

    internal static AdmittedEveNativeQuery Query(EveOrdinaryEffectPlan plan, StaticAttributeQuery[] roots)
    {
        var result = EveNativeGraphAdmission.CompileExpanded(plan.InstancePlan, plan.InstancePlan.Data,
            plan.Expansions, roots);
        Assert.Null(result.Error); var query = Assert.IsType<AdmittedEveNativeQuery>(result.Query);
        Assert.Same(plan.InstancePlan, query.InstancePlan);
        for (var i = 0; i < plan.Expansions.Count; i++) Assert.Same(plan.Expansions[i], query.Expansions[i]);
        return query;
    }

    internal static void Edges(IReadOnlyList<DogmaModifier> expected, IReadOnlyList<EveDeclarativeEdge> actual)
    {
        Assert.Equal(expected.Select(e => e.Id), actual.Select(e => e.Id));
        for (var i = 0; i < expected.Count; i++)
        {
            var left = expected[i]; var right = actual[i];
            Assert.Equal(left.SourceId, right.SourceId); Assert.Equal(left.SourceAttribute, right.SourceAttribute);
            Assert.Equal(left.TargetId, right.TargetId); Assert.Equal(left.TargetAttribute, right.TargetAttribute);
            Assert.Equal(left.Operation, right.Operation); Assert.Equal(left.PenaltyEligible, right.PenaltyEligible);
            Assert.Equal(left.EffectId, right.EffectId); Assert.Equal(left.PenaltyGroup, right.PenaltyGroup);
            PropulsionFormulaTests.Formula(left.Formula, right.Formula);
        }
    }

    internal static void Coverage(PropulsionFixture fixture, EveFitAnalysis expected, EveOrdinaryEffectResult actual)
    {
        Assert.Equal(expected.Coverage.Count, actual.Coverage.Count);
        for (var i = 0; i < actual.Coverage.Count; i++)
        {
            var left = expected.Coverage[i]; var right = actual.Coverage[i];
            Assert.Equal(left.SourceId, right.SourceId); Assert.Equal(left.EffectId, right.EffectId);
            Assert.Equal(left.Name, right.Name); Assert.Equal(left.MatchedTargets, right.TargetCount);
            Assert.Equal(State(left.Status), right.State);
            var instance = fixture.Plan.Instances[right.InstanceOrdinal];
            var dogma = fixture.Data.TypeDogma.Single(t => t.Record.Id == instance.TypeId);
            var declared = dogma.Effects[right.EffectOrdinal];
            Assert.Equal(instance.TypeId, right.TypeId); Assert.Equal(instance.GroupId, right.GroupId);
            Assert.Equal(instance.CategoryId, right.CategoryId); Assert.Equal(instance.Online, right.Online);
            Assert.Equal(instance.Overheated, right.Overheated); Assert.Equal(declared.IsDefault, right.IsDefault);
            Assert.Equal(declared.EffectId, right.EffectId); Assert.Same(dogma.Record, right.TypeDogmaSource);
            var effect = fixture.Data.Effects.Single(e => e.Record.Id == right.EffectId);
            Assert.Equal(effect.CategoryId, right.EffectCategoryId); Assert.Same(effect.Record, right.EffectSource);
            Sources(fixture, right.TypeDogmaSource); Sources(fixture, right.EffectSource);
        }
    }

    private static EveOrdinaryEffectState State(string status) => status switch
    {
        "external_skill_state" => EveOrdinaryEffectState.ExternalSkillState,
        "installation_marker" => EveOrdinaryEffectState.InstallationMarker,
        "inactive_state" => EveOrdinaryEffectState.InactiveState,
        "outside_static_projection" => EveOrdinaryEffectState.OutsideStaticProjection,
        "applied_static" => EveOrdinaryEffectState.AppliedStatic,
        "resolved_no_targets" => EveOrdinaryEffectState.ResolvedNoTargets,
        "unsupported_static" => EveOrdinaryEffectState.Unsupported,
        _ => throw new InvalidOperationException(status)
    };

    private static void Instances(PropulsionFixture fixture, PropulsionObserved expected)
    {
        Assert.Equal(expected.Definitions.Keys.Order(), fixture.Plan.Definitions.Select(d => d.Record.Id).Order());
        foreach (var actual in fixture.Plan.Definitions)
        {
            var raw = expected.Definitions[actual.Record.Id];
            Assert.Equal(raw.Name, actual.Name); Assert.Equal(raw.UnitId, actual.UnitId);
            Assert.Equal(raw.Stackable, actual.Stackable);
            StaticDataFixture.Bits(raw.DefaultValue, actual.DefaultValue);
            Assert.Equal(raw.MinAttributeId, actual.MinAttributeId);
            Assert.Equal(raw.MaxAttributeId, actual.MaxAttributeId);
            Sources(fixture, actual.Record);
        }
        var snapshot = expected.Snapshot!;
        Assert.Subset(expected.Definitions.Keys.ToHashSet(), snapshot.Graph.Definitions.Keys.ToHashSet());
        Assert.Equal(snapshot.Graph.Items.Select(i => i.Id), fixture.Plan.Instances.Select(i => i.Id));
        foreach (var raw in snapshot.Graph.Items)
        {
            var actual = fixture.Plan.Instances.Single(i => i.Id == raw.Id);
            Assert.Equal(raw.TypeId, actual.TypeId); Assert.Equal(raw.GroupId, actual.GroupId);
            Assert.Equal(raw.CategoryId, actual.CategoryId); Assert.Equal(raw.OwnerId, actual.OwnerId);
            Assert.Equal(raw.ShipId, actual.ShipId); Assert.Equal(raw.LocationId, actual.LocationId);
            Assert.Equal(raw.OtherId, actual.OtherId); Assert.Equal(raw.Online, actual.Online);
            Assert.Equal(raw.Overheated, actual.Overheated);
            Assert.Equal(raw.RequiredSkills.OrderBy(p => p.Key), actual.RequiredSkills.OrderBy(p => p.Key));
            Assert.Equal(raw.Attributes.Keys.Order(), actual.Attributes.Keys.Order());
            foreach (var (id, value) in raw.Attributes)
            {
                StaticDataFixture.Bits(value.Value, actual.Attributes[id].Value);
                Assert.Equal(value.Origin, actual.Attributes[id].Origin);
                Sources(fixture, actual.Attributes[id].Source);
            }
        }
    }

    internal static void Sources(PropulsionFixture fixture, EveStaticRecord record)
    {
        Assert.NotEmpty(record.Sources);
        foreach (var source in record.Sources)
        {
            var raw = fixture.Files.Content[source.File.Path];
            Assert.Equal(raw.Length, source.File.Bytes); Assert.Equal(StaticDataFixture.Hash(raw), source.File.Sha256);
            Assert.Equal(StaticDataFixture.Blob(raw), source.File.GitBlob);
            Assert.Equal(StaticDataFixture.Lines(raw)[source.Line - 1], source.RawLine);
            Assert.Equal(record.Id, JsonDocument.Parse(source.RawLine).RootElement.GetProperty("_key").GetInt32());
        }
    }

    internal static object? Failure(Exception? error)
    {
        if (error is null) return null;
        var engine = error as EngineException;
        return new { type = error.GetType().FullName, error.Message, Code = engine?.Code,
            Details = engine?.Details, Issues = engine?.Issues, fullException = error.ToString() };
    }

    private static object Identity(Assembly assembly)
    {
        var path = assembly.Location; var pdb = Path.ChangeExtension(path, ".pdb");
        return new { assembly.FullName, path, mvid = assembly.ManifestModule.ModuleVersionId,
            sha256 = File.Exists(path) ? StaticDataFixture.Hash(File.ReadAllBytes(path)) : null,
            pdb, pdbSha256 = File.Exists(pdb) ? StaticDataFixture.Hash(File.ReadAllBytes(pdb)) : null };
    }

    private static object FileIdentity(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var version = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
        return new { path, bytes = bytes.Length, sha256 = StaticDataFixture.Hash(bytes),
            version.FileVersion, version.ProductVersion };
    }

    internal static byte[] Serialize(object? value, params JsonConverter[] converters)
        => JsonSerializer.SerializeToUtf8Bytes(value, Options(converters));

    internal static void Validate(object? value, params JsonConverter[] converters)
        => JsonSerializer.Serialize(Stream.Null, value, Options(converters));

    private static JsonSerializerOptions Options(JsonConverter[] converters)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new ExactDouble());
        foreach (var converter in converters) options.Converters.Add(converter);
        return options;
    }

    private sealed class ExactDouble : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToUInt64Bits(value).ToString("x16"));
    }
}
