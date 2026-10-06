using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.TargetingUtilities;

public sealed class TargetingUtilityTests
{
    public static IEnumerable<object[]> NaturalCases()
    {
        foreach (var type in new[] { 581, 1182, 4250 })
            foreach (var state in new[] { 0, 1, 2 }) yield return [type, state];
    }

    [Theory, MemberData(nameof(NaturalCases))]
    public void Three_natural_utilities_preserve_complete_graph_in_all_states(int type, int state)
        => new TargetingUtilityFixture(type, active: state == 2, online: state != 0).Check(f =>
        {
            var (_, plan, _) = TargetingUtilityComparisons.Compare(f);
            var row = Assert.Single(plan.Coverage, c => c.SourceId == "module.utility" && c.EffectId == f.Effect);
            Assert.Equal(state == 2 ? EveOrdinaryEffectState.OutsideStaticProjection
                : EveOrdinaryEffectState.InactiveState, row.State);
            Assert.Null(row.TargetCount); Assert.Null(row.Error);
            Assert.DoesNotContain(plan.Expansions, e => e.SourceId == row.SourceId && e.EffectId == row.EffectId);
            if (type == 1182)
            {
                var online = plan.Expansions.Where(e => e.SourceId == "module.utility" && e.EffectId == 118);
                Assert.Equal(state != 0 ? 1 : 0, online.Count());
                if (state != 0)
                    Assert.Equal(new[] { (237, 76, 4), (242, 79, 4), (235, 192, 2) },
                        Assert.Single(online).Edges.Select(e => (e.SourceAttribute, e.TargetAttribute, e.Operation)));
            }
        });

    [Theory]
    [InlineData(1)] [InlineData(3)] [InlineData(5)]
    public void Auto_targeting_uses_original_online_edge_and_pilot_skills_once(int level)
        => new TargetingUtilityFixture(1182).Check(f =>
        {
            f.Request["skills"]!["3429"] = level;
            var (_, plan, _) = TargetingUtilityComparisons.Compare(f);
            TargetingUtilityComparisons.NoTargetEdges(f, plan);
            Assert.Single(plan.Expansions, e => e.SourceId == "module.utility" && e.EffectId == 118);
        });

    [Fact]
    public void Tractor_public_generic_empty_expansion_still_requires_an_adapter()
        => new TargetingUtilityFixture(4250).Check(f =>
        {
            f.Admit(); var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.utility", 2255);
            Assert.Null(generic.Error); Assert.Equal(EveDeclarativeEffectState.RequiresAdapter,
                generic.Expansion!.State); Assert.Empty(generic.Expansion.Edges);
            var (_, plan, _) = TargetingUtilityComparisons.Compare(f);
            TargetingUtilityComparisons.NoTargetEdges(f, plan);
        });
}
