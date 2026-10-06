using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Energy;

public sealed class EnergyTests
{
    [Theory]
    [InlineData(529, true, 1)] [InlineData(529, false, 1)]
    [InlineData(533, true, 1)] [InlineData(533, false, 1)]
    [InlineData(530, true, 1)] [InlineData(530, false, 1)]
    [InlineData(529, true, 3)] [InlineData(529, false, 3)]
    [InlineData(533, true, 3)] [InlineData(533, false, 3)]
    [InlineData(530, true, 3)] [InlineData(530, false, 3)]
    [InlineData(529, true, 5)] [InlineData(529, false, 5)]
    [InlineData(533, true, 5)] [InlineData(533, false, 5)]
    [InlineData(530, true, 5)] [InlineData(530, false, 5)]
    public void Natural_sources_preserve_public_graph_bits_and_no_energy_edges(int type, bool active, int level)
    {
        var files = new StaticDataFixture(); var request = EnergyFixture.Request(files, type, active);
        request["skills"]!["3423"] = level;
        using var fixture = new EnergyFixture($"natural-{type}-{active}-{level}", files, request);
        var expected = EnergyReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.Null(expected.CompileFailure);
        Assert.Empty(expected.Analysis!.Errors); Assert.True(expected.Analysis.StaticCoverageComplete);
        Assert.Equal(active, expected.Analysis.Energy["energy"].Active);
        var actual = EnergyReference.Application(fixture, expected);
        Success(fixture, actual, type); fixture.Complete();
    }

    [Theory]
    [InlineData(97, 1)] [InlineData(73, 1)] [InlineData(6, 0)]
    [InlineData(54, 0)] [InlineData(2044, 0)]
    public void Allowed_source_values_match_fresh_public_bits(int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 533, attribute, value);
        using var fixture = new EnergyFixture($"allowed-{attribute}", files, EnergyFixture.Request(files, 533));
        var expected = EnergyReference.Run(fixture);
        Assert.Null(expected.CompileFailure); Assert.Empty(expected.Analysis!.Errors);
        Success(fixture, EnergyReference.Application(fixture, expected), 533); fixture.Complete();
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_falloff_uses_only_official_zero_default_and_retains_trace(bool active)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 529, 2044, null);
        using var fixture = new EnergyFixture("official-default-" + active, files,
            EnergyFixture.Request(files, 529, active));
        var expected = EnergyReference.Run(fixture);
        Assert.Null(expected.CompileFailure);
        var trace = expected.Traces!["module.energy/2044"];
        Assert.Equal("declared_dogma_default", trace.Origin);
        StaticDataFixture.Bits(0, trace.Value);
        Success(fixture, EnergyReference.Application(fixture, expected), 529); fixture.Complete();
    }

    internal static int Effect(int type) => type switch { 529 => 6184, 533 => 6187, _ => 6197 };

    [Fact]
    public void Later_public_NOS_projection_rejection_does_not_become_a_static_Validate_gate()
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 530, 1945, 2);
        using var fixture = new EnergyFixture("project-override", files, EnergyFixture.Request(files, 530));
        var expected = EnergyReference.Run(fixture);
        EnergyReference.PublicExceptions(expected, "EVE_ENERGY_OVERRIDE", "Boolean NOS override required.");
        Success(fixture, EnergyReference.Native(fixture), 530);
        fixture.Complete();
    }

    internal static void Success(EnergyFixture fixture, EveOrdinaryEffectResult actual, int type)
    {
        Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
        var coverage = Assert.Single(actual.Coverage, c => c.SourceId == "module.energy"
            && c.EffectId == Effect(type));
        Assert.Equal(EveOrdinaryEffectState.OutsideStaticProjection, coverage.State);
        Assert.Null(coverage.TargetCount); Assert.Null(coverage.Error);
        Assert.DoesNotContain(actual.Plan.Expansions, e => e.EffectId is 6184 or 6187 or 6197);
        Assert.DoesNotContain(actual.Plan.Expansions.SelectMany(e => e.Edges),
            e => e.EffectId is 6184 or 6187 or 6197);
        Assert.Same(fixture.Plan, actual.Plan.InstancePlan);
        Assert.Equal(fixture.Data.Binding, actual.Plan.Binding);
        Assert.Equal(fixture.Plan.InputSha256, actual.Plan.InputSha256);
        Assert.Equal(fixture.Data.SubsetSha256, actual.Plan.SubsetSha256);
        Assert.Equal(fixture.Data.SourceManifestSha256, actual.Plan.SourceManifestSha256);
    }
}
