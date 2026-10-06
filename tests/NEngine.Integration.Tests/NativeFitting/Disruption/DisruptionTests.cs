using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Disruption;

public sealed class DisruptionTests
{
    [Theory]
    [InlineData(1968, true, false)] [InlineData(1968, false, false)]
    [InlineData(1969, true, false)] [InlineData(1969, false, false)]
    [InlineData(2108, true, false)] [InlineData(2108, false, false)]
    [InlineData(37543, true, false)] [InlineData(37543, false, false)]
    [InlineData(1968, true, true)] [InlineData(1969, true, true)]
    [InlineData(2108, true, true)] [InlineData(37543, true, true)]
    public void Natural_unscripted_sources_match_full_public_graph_and_all_bits(int type, bool active, bool hot)
    {
        var files = new StaticDataFixture();
        using var fixture = new DisruptionFixture($"natural-{type}-{active}-{hot}", files,
            DisruptionFixture.Request(files, type, active, overheated: hot));
        var expected = DisruptionReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.Null(expected.CompileFailure);
        Assert.True(expected.Analysis!.StaticCoverageComplete); Assert.Empty(expected.Analysis.Errors);
        Assert.Equal(active, expected.Analysis.Disruption["disrupt"].Active);
        Assert.Null(expected.Analysis.Disruption["disrupt"].ScriptTypeId);
        Success(fixture, DisruptionReference.Application(fixture, expected), type); fixture.Complete();
    }

    [Theory]
    [InlineData(6, 0)] [InlineData(73, 1)] [InlineData(54, 0)] [InlineData(2044, 0)]
    public void Legal_activation_boundaries_preserve_public_bits(int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 2108, attribute, value);
        using var fixture = new DisruptionFixture("allowed-" + attribute, files,
            DisruptionFixture.Request(files, 2108));
        var expected = DisruptionReference.Run(fixture); Assert.Null(expected.CompileFailure);
        Success(fixture, DisruptionReference.Application(fixture, expected), 2108); fixture.Complete();
    }

    [Theory]
    [InlineData(1968, 309, 1)] [InlineData(2108, 767, 1)]
    [InlineData(37543, 547, 1)] [InlineData(37543, 848, -1)]
    [InlineData(2108, 767, -101)]
    public void Later_Project_strength_sign_and_bounds_are_not_static_Validate_constraints(
        int type, int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, type, attribute, value);
        using var fixture = new DisruptionFixture($"project-{type}-{attribute}-{value}", files,
            DisruptionFixture.Request(files, type));
        var expected = DisruptionReference.Run(fixture);
        if (type == 2108 && attribute == 767 && value == -101)
        {
            Assert.Null(expected.AnalyzeFailure); Assert.Null(expected.CompileFailure);
            var trace = expected.Traces!["module.disrupt/767"];
            Assert.Equal(BitConverter.DoubleToInt64Bits(-101), BitConverter.DoubleToInt64Bits(trace.BaseValue));
            Assert.Equal(BitConverter.DoubleToInt64Bits(-99), BitConverter.DoubleToInt64Bits(trace.Value));
            Success(fixture, DisruptionReference.Application(fixture, expected), type);
            fixture.Complete(); return;
        }
        DisruptionReference.PublicExceptions(expected, "EVE_DISRUPTION_VALUE",
            "Disruption strength has an unsupported sign or magnitude.");
        Success(fixture, DisruptionReference.Native(fixture), type); fixture.Complete();
    }

    [Fact]
    public void Actual_post_bound_strength_below_minus100_is_a_public_Project_error_only()
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Value(files, 2108, 767, -101);
        PropulsionFixture.Value(files, 2108, 6205, -101);
        using var fixture = new DisruptionFixture("project-effective-below-minus100", files,
            DisruptionFixture.Request(files, 2108));
        var expected = DisruptionReference.Run(fixture);
        DisruptionReference.PublicExceptions(expected, "EVE_DISRUPTION_VALUE",
            "Disruption strength has an unsupported sign or magnitude.");
        Success(fixture, DisruptionReference.Native(fixture), 2108); fixture.Complete();
    }

    internal static int Effect(int type) => type switch { 1968 or 1969 => 6422, 2108 => 6424, _ => 6423 };
    internal static void Success(DisruptionFixture fixture, EveOrdinaryEffectResult actual, int type)
    {
        Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.disrupt" && c.EffectId == Effect(type));
        Assert.Equal(EveOrdinaryEffectState.OutsideStaticProjection, row.State);
        Assert.Null(row.TargetCount); Assert.Null(row.Error);
        Assert.DoesNotContain(actual.Plan.Expansions, e => e.EffectId is 6422 or 6423 or 6424);
        Assert.DoesNotContain(actual.Plan.Expansions.SelectMany(e => e.Edges),
            e => e.EffectId is 6422 or 6423 or 6424);
        Assert.Same(fixture.Plan, actual.Plan.InstancePlan); Assert.Same(fixture.Data, fixture.Plan.Data);
        Assert.Equal(fixture.Data.Binding, actual.Plan.Binding);
        Assert.Equal(fixture.Plan.InputSha256, actual.Plan.InputSha256);
        Assert.Equal(fixture.Data.SubsetSha256, actual.Plan.SubsetSha256);
        Assert.Equal(fixture.Data.SourceManifestSha256, actual.Plan.SourceManifestSha256);
    }
}
