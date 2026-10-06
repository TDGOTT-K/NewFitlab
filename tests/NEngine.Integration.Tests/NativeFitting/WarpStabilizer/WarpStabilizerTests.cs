using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpStabilizer;

public sealed class WarpStabilizerTests
{
    [Theory]
    [InlineData(10998, true)] [InlineData(10998, false)]
    [InlineData(11640, true)] [InlineData(11640, false)]
    public void Natural_public_success_preserves_ordered_graph_all_root_bits_and_exact_stabilizer_edge(
        int type, bool active)
    {
        var files = new StaticDataFixture();
        using var fixture = new WarpStabilizerFixture($"natural-{type}-{active}", files,
            WarpStabilizerFixture.Request(files, type, active));
        var expected = WarpStabilizerReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        Assert.True(expected.Analysis.StaticCoverageComplete); Assert.Empty(expected.Analysis.Errors);
        Assert.Null(expected.CompileFailure); Assert.NotNull(expected.Snapshot);
        var actual = WarpStabilizerReference.Application(fixture, expected);
        var coverage = Assert.Single(actual.Coverage, c => c.SourceId == "module.stab" && c.EffectId == 8121);
        if (active)
        {
            Assert.Equal(EveOrdinaryEffectState.AppliedStatic, coverage.State); Assert.Equal(1, coverage.TargetCount);
            var expansion = Assert.Single(actual.Plan!.Expansions, e => e.EffectId == 8121);
            Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
            Assert.Same(fixture.Plan, expansion.Plan.InstancePlan);
            Assert.Same(coverage.EffectSource, expansion.EffectSource);
            Assert.Equal(fixture.Data.Binding, expansion.Binding); Assert.Equal(fixture.Plan.InputSha256,
                expansion.InputSha256); Assert.Equal(fixture.Data.SubsetSha256, expansion.SubsetSha256);
            Assert.Equal(fixture.Data.SourceManifestSha256, expansion.SourceManifestSha256);
            var edge = Assert.Single(expansion.Edges);
            Assert.Equal("module.stab.8121", edge.Id); Assert.Equal("module.stab", edge.SourceId);
            Assert.Equal(105, edge.SourceAttribute); Assert.Equal("ship", edge.TargetId);
            Assert.Equal(104, edge.TargetAttribute); Assert.Equal(2, edge.Operation);
            Assert.False(edge.PenaltyEligible); Assert.Null(edge.Formula); Assert.Equal(8121, edge.EffectId);
            Assert.Equal("default", edge.PenaltyGroup);
        }
        else
        {
            Assert.Equal(EveOrdinaryEffectState.InactiveState, coverage.State);
            Assert.DoesNotContain(actual.Plan!.Expansions, e => e.EffectId == 8121);
        }
        fixture.Complete();
    }

    [Theory]
    [InlineData(6, 0)] [InlineData(73, 1)] [InlineData(669, 1)]
    [InlineData(105, -1)] [InlineData(105, -1000000000)]
    public void Legal_source_boundary_values_are_compared_to_fresh_public_success(int attribute, double value)
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 10998, attribute, value);
        using var fixture = new WarpStabilizerFixture($"allowed-{attribute}-{value}", files,
            WarpStabilizerFixture.Request(files, 10998));
        var expected = WarpStabilizerReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        Assert.Empty(expected.Analysis.Errors); Assert.Null(expected.CompileFailure);
        var actual = WarpStabilizerReference.Application(fixture, expected);
        Assert.Null(actual.Error); Assert.NotNull(actual.Plan); fixture.Complete();
    }
}
