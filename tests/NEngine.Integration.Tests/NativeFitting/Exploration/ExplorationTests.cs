using NEngine.Admission.NativeFitting;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Exploration;

public sealed class ExplorationTests
{
    public static IEnumerable<object[]> NaturalCases()
    {
        foreach (var type in new[] { 22175, 22177, 25861 })
            foreach (var state in new[] { 0, 1, 2 }) yield return [type, state];
    }

    public static IEnumerable<object[]> SkillCases()
    {
        foreach (var type in new[] { 22175, 22177, 25861 })
            foreach (var level in new[] { 1, 3, 5 }) yield return [type, level];
    }

    [Theory, MemberData(nameof(NaturalCases))]
    public void Three_natural_sources_preserve_complete_graph_in_all_states(int type, int state)
        => new ExplorationFixture(type, active: state == 2, online: state != 0).Check(f =>
        {
            var (_, plan, _) = ExplorationComparisons.Compare(f);
            ExplorationComparisons.NoTargetEdges(f, plan, state == 2);
        });

    [Theory, MemberData(nameof(SkillCases))]
    public void Source_skill_levels_remain_original_frozen_graph_inputs(int type, int level)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Request["skills"]![f.Skill.ToString()] = level;
            var (_, plan, _) = ExplorationComparisons.Compare(f);
            ExplorationComparisons.NoTargetEdges(f, plan);
        });

    [Theory]
    [InlineData(22175)] [InlineData(22177)] [InlineData(25861)]
    public void Public_generic_empty_expansion_still_requires_adapter(int type)
        => new ExplorationFixture(type).Check(f =>
        {
            f.Admit(); var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.exploration",
                f.Effect);
            Assert.Null(generic.Error); Assert.Equal(EveDeclarativeEffectState.RequiresAdapter,
                generic.Expansion!.State); Assert.Empty(generic.Expansion.Edges);
            var (_, plan, _) = ExplorationComparisons.Compare(f);
            ExplorationComparisons.NoTargetEdges(f, plan);
        });
}
