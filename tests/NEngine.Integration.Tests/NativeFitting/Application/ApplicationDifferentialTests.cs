using System.Text;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Graph;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public sealed class ApplicationDifferentialTests(ApplicationFixture fixture) : IClassFixture<ApplicationFixture>
{
    [Theory]
    [InlineData("original")]
    [InlineData("reversed")]
    [InlineData("offline")]
    [InlineData("active")]
    [InlineData("overheated")]
    public void Five_real_requests_compare_entire_frozen_application_and_ordered_roots(string variant)
    {
        var request = fixture.Request();
        switch (variant)
        {
            case "reversed":
                var items = request["items"]!.AsArray();
                var reversed = items.Reverse().Select(i => i!.DeepClone()).ToArray();
                items.Clear(); foreach (var item in reversed) items.Add(item);
                break;
            case "offline": ApplicationFixture.Modules(request, "online", false); break;
            case "active": ApplicationFixture.Modules(request, "active", true); break;
            case "overheated": ApplicationFixture.Modules(request, "overheated", true); break;
        }
        var bytes = variant == "original" ? fixture.Original.Request("rifter-example-skills")
            : NativeFitting.Input.InstanceFixture.Bytes(request);
        var instances = fixture.Original.Plan(bytes);
        var application = ApplicationFixture.Success(ApplicationFixture.Apply(instances));
        // Complete frozen producer decides the expected graph and automatic coverage independently.
        var input = NEngine.Core.Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(bytes));
        var frozen = new EveFitting(fixture.Store, useAnalysisCache: false).Compile(input);
        var export = frozen.ExportGraph();
        var roots = new List<StaticAttributeQuery> { new("ship", 37) };
        foreach (var gun in new[] { "module.gun1", "module.gun2", "module.gun3" })
            foreach (var attribute in new[] { 51, 54, 64, 158, 160 }) roots.Add(new(gun, attribute));
        Assert.Equal(16, roots.Count);
        var query = NativeGraphFixture.Query(instances, application.Selections
            .Select(s => new EveNativeEffectSelection(s.SourceId, s.EffectId)).ToArray(), roots);
        NativeGraphOracle.Compare(query, export.Graph, frozen.Analysis.SemanticBindings);
        NativeGraphOracle.CompareBindings(frozen.Analysis.SemanticBindings, application.SemanticBindings);
        CompareCoverage(frozen.Analysis.Coverage, application.Coverage);
        Assert.Equal(16, query.Evaluate().Results.Count);
        Assert.Equal(-1, query.Evaluate().UnsupportedQueryIndex);
        Assert.All(query.Evaluate().Results, value =>
        {
            Assert.Equal(StaticQueryStatus.Success, value.Status);
            Assert.Equal(NEngine.Kernel.Attributes.AttributeFault.None, value.Fault);
            Assert.Equal($"queries[{value.RequestIndex}]", value.Location);
        });
        ApplicationAssertions.Provenance(application);
    }

    internal static void CompareCoverage(IReadOnlyList<EveEffectStatus> expected,
        IReadOnlyList<EveOrdinaryEffectCoverage> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var n = 0; n < expected.Count; n++)
        {
            var e = expected[n]; var a = actual[n];
            Assert.Equal(e.SourceId, a.Instance.Id); Assert.Equal(e.EffectId, a.Effect.Record.Id);
            Assert.Equal(e.Name, a.Effect.Name); Assert.Equal(e.Status, Snake(a.State.ToString()));
            Assert.Equal(e.Reason, a.Reason); Assert.Equal(e.MatchedTargets, a.MatchedTargets);
        }
    }

    [Fact]
    public void Original_caracal_rejects_first_real_missile_adapter_and_keeps_frozen_diagnostic_prefix()
    {
        var bytes = fixture.Original.Request("caracal-heavy-example-skills");
        var instances = fixture.Original.Plan(bytes);
        var result = ApplicationFixture.Apply(instances);
        Assert.False(result.Succeeded); Assert.Null(result.Plan);
        var error = Assert.IsType<EveOrdinaryEffectError>(result.Error);
        Assert.Equal(EveOrdinaryEffectFailure.Capability, error.Category);
        Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", error.Code);
        Assert.Equal(17, error.InstanceOrdinal); Assert.Equal(2, error.EffectOrdinal);
        Assert.Equal("skill.3321", error.Instance!.Id); Assert.Equal(660, error.Reference!.EffectId);
        Assert.Equal(54, result.Coverage.Count); Assert.Empty(error.Effect!.Modifiers);
        Assert.Same(instances.Instances[17], error.Instance);
        Assert.Equal(8, instances.Instances.Where(i => i.TypeId is 3321 or 3324)
            .Sum(i => instances.Data.TypeDogma.Single(d => d.Record.Id == i.TypeId)
                .Effects.Count(e => e.EffectId is 660 or 661 or 662 or 668)));
        var input = NEngine.Core.Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(bytes));
        var frozen = new EveFitting(fixture.Store, useAnalysisCache: false).Compile(input);
        Assert.Equal(64, frozen.Analysis.Coverage.Count);
        CompareCoverage(frozen.Analysis.Coverage.Take(result.Coverage.Count).ToArray(), result.Coverage);
        NativeGraphOracle.CompareBindings(frozen.Analysis.SemanticBindings, result.SemanticBindings);
        Assert.Empty(result.SemanticBindings);
        Assert.Equal(660, frozen.Analysis.Coverage[result.Coverage.Count].EffectId);
        Assert.Equal("applied_static", frozen.Analysis.Coverage[result.Coverage.Count].Status);
    }
    private static string Snake(string name) => string.Concat(name.Select((c, i) =>
        i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
