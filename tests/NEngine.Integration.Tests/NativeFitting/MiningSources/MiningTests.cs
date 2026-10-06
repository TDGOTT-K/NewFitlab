using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MiningSources;

public sealed class MiningTests
{
    public static IEnumerable<object[]> NaturalStates()
    {
        foreach (var type in new[] { 483, 17482, 25266 })
            foreach (var state in new[] { 0, 1, 2 }) yield return [type, state];
    }

    [Theory]
    [MemberData(nameof(NaturalStates))]
    public void Natural_sources_preserve_both_public_entries_all_roots_and_original_role(int type, int state)
        => new MiningFixture(type, active: state == 2, online: state != 0).Check(f =>
        {
            var (reference, plan, _) = MiningComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            Assert.True(reference.Analysis.StaticCoverageComplete);
            MiningComparisons.NoMiningEdges(f, plan, state == 2
                ? EveOrdinaryEffectState.OutsideStaticProjection : EveOrdinaryEffectState.InactiveState);
            var module = f.Plan.Instances.Single(i => i.Id == "module.miner");
            Assert.Equal(type, module.TypeId); Assert.Equal(7, module.CategoryId);
            Assert.Contains(f.Skill, module.RequiredSkills.Keys);
            Assert.Equal(state != 0, module.Online);
            Assert.Equal(state == 2, f.Plan.DeclaredStates.Single(s => s.InstanceId == module.Id).Active);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Modifiers,
                e => e.SourceId == module.Id && e.EffectId == f.Effect);
            if (state == 2) Assert.Equal(type == 483 ? 197 : type == 17482 ? 263 : 202,
                reference.Snapshot.EvaluationKeys.Count);
            else Assert.Empty(reference.Analysis.Capacitor!.Consumers);
        });

    [Theory]
    [InlineData(483)] [InlineData(17482)] [InlineData(25266)]
    public void Generic_declaration_cannot_create_mining_or_collection_edges(int type)
        => new MiningFixture(type).Check(f =>
        {
            f.Admit(); var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data,
                "module.miner", f.Effect);
            Assert.Null(generic.Error); Assert.Empty(generic.Expansion!.Edges);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion.State);
            var denied = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("ship", 9, true)]);
            Assert.Null(denied.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, denied.Error!.Category);
        });

    [Fact]
    public void One_altered_bit_or_missing_graph_edge_is_a_hard_failure()
        => new MiningFixture().Check(f =>
        {
            var (reference, plan, query) = MiningComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => MiningComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            var expansion = plan.Expansions.First(e => e.Edges.Count > 0);
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
                plan.Expansions.Where(e => !ReferenceEquals(e, expansion)).ToArray(), query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
        });
}
