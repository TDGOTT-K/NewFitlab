using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

public sealed class WarpSourceTests
{
    [Theory]
    [InlineData(3242, false, 2)] [InlineData(3242, true, 2)]
    [InlineData(3242, false, 5)] [InlineData(3242, true, 5)]
    [InlineData(3244, false, 2)] [InlineData(3244, true, 2)]
    [InlineData(3244, false, 5)] [InlineData(3244, true, 5)]
    [InlineData(447, false, 2)] [InlineData(447, true, 2)]
    [InlineData(447, false, 5)] [InlineData(447, true, 5)]
    [InlineData(448, false, 2)] [InlineData(448, true, 2)]
    [InlineData(448, false, 5)] [InlineData(448, true, 5)]
    public void Natural_sources_match_full_public_graph_and_bits(int type, bool hot, int level)
    {
        var files = new StaticDataFixture(); var request = WarpSourceFixture.Request(files, type,
            overheated: hot); request["skills"]!["3435"] = level;
        using var fixture = new WarpSourceFixture($"natural-{type}-{hot}-{level}", files, request);
        var expected = WarpSourceReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.Null(expected.CompileFailure);
        Assert.True(expected.Analysis!.StaticCoverageComplete); Assert.Empty(expected.Analysis.Errors);
        var projection = expected.Analysis.WarpDisruption["tackle"];
        Assert.True(projection.Active); Assert.Equal(hot, projection.Overheated);
        Assert.Equal(type is 447 or 448 ? 5 : 1, projection.TargetRules.Count);
        Assert.Equal(type is 447 or 448 ? new[] { 6441, 6442 } : [],
            projection.StoppedEffects.Select(e => e.EffectId));
        Success(fixture, WarpSourceReference.Application(fixture, expected), type); fixture.Complete();
    }

    [Theory]
    [InlineData(3242, true)] [InlineData(3244, true)] [InlineData(447, true)] [InlineData(448, true)]
    [InlineData(3242, false)] [InlineData(3244, false)] [InlineData(447, false)] [InlineData(448, false)]
    public void Inactive_and_offline_sources_keep_original_public_potential_and_graph(int type, bool online)
    {
        var files = new StaticDataFixture();
        using var fixture = new WarpSourceFixture($"inactive-{type}-{online}", files,
            WarpSourceFixture.Request(files, type, active: false, online: online));
        var expected = WarpSourceReference.Run(fixture); Assert.Null(expected.CompileFailure);
        if (online) Assert.False(expected.Analysis!.WarpDisruption["tackle"].Active);
        else Assert.Empty(expected.Analysis!.WarpDisruption);
        Success(fixture, WarpSourceReference.Application(fixture, expected), type); fixture.Complete();
    }

    [Theory]
    [InlineData(3242, 105, 0)] [InlineData(3242, 105, 1000000000)]
    [InlineData(447, 105, 1)] [InlineData(447, 105, 1000000000)]
    [InlineData(447, 1350, 1)] [InlineData(447, 1350, 1000000000)]
    [InlineData(447, 1470, 1)] [InlineData(3242, 6, 0)] [InlineData(3242, 54, 0)]
    public void Legal_integral_strength_and_activation_boundaries_preserve_all_roots(
        int type, int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, type, attribute, value);
        using var fixture = new WarpSourceFixture($"allowed-{type}-{attribute}-{value}", files,
            WarpSourceFixture.Request(files, type));
        var expected = WarpSourceReference.Run(fixture); Assert.Null(expected.CompileFailure);
        Success(fixture, WarpSourceReference.Application(fixture, expected), type); fixture.Complete();
    }

    [Fact]
    public void Project_timing_bound_is_separate_from_positive_raw_Validate_duration()
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 3242, 73, 0.5);
        using var fixture = new WarpSourceFixture("project-duration", files, WarpSourceFixture.Request(files, 3242));
        var expected = WarpSourceReference.Run(fixture);
        WarpSourceReference.PublicExceptions(expected, "EVE_WARP_VALUE",
            "Bounded fitted timing, cost and range required.");
        Success(fixture, WarpSourceReference.Native(fixture), 3242); fixture.Complete();
    }

    internal static int Effect(int type) => type is 3242 or 3244 ? 39 : 5934;
    internal static void Success(WarpSourceFixture fixture, EveOrdinaryEffectResult actual, int type)
    {
        Assert.Null(actual.Error); Assert.NotNull(actual.Plan);
        var row = Assert.Single(actual.Coverage, c => c.SourceId == "module.tackle" && c.EffectId == Effect(type));
        Assert.Equal(EveOrdinaryEffectState.OutsideStaticProjection, row.State);
        Assert.Null(row.TargetCount); Assert.Null(row.Error);
        Assert.DoesNotContain(actual.Plan.Expansions, e => e.EffectId is 39 or 5934);
        Assert.DoesNotContain(actual.Plan.Expansions.SelectMany(e => e.Edges), e => e.EffectId is 39 or 5934);
        Assert.Same(fixture.Plan, actual.Plan.InstancePlan); Assert.Same(fixture.Data, fixture.Plan.Data);
        Assert.Equal(fixture.Data.Binding, actual.Plan.Binding);
        Assert.Equal(fixture.Plan.InputSha256, actual.Plan.InputSha256);
        Assert.Equal(fixture.Data.SubsetSha256, actual.Plan.SubsetSha256);
        Assert.Equal(fixture.Data.SourceManifestSha256, actual.Plan.SourceManifestSha256);
    }
}
