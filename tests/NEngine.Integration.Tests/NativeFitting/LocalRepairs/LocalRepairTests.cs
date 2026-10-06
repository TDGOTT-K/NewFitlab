using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.LocalRepairs;

public sealed class LocalRepairTests
{
    [Theory]
    [InlineData(399, false, false)] [InlineData(399, true, false)] [InlineData(399, true, true)]
    [InlineData(400, false, false)] [InlineData(400, true, false)] [InlineData(400, true, true)]
    [InlineData(523, false, false)] [InlineData(523, true, false)] [InlineData(523, true, true)]
    [InlineData(1183, false, false)] [InlineData(1183, true, false)] [InlineData(1183, true, true)]
    [InlineData(524, false, false)] [InlineData(524, true, false)] [InlineData(524, true, true)]
    [InlineData(2355, false, false)] [InlineData(2355, true, false)] [InlineData(2355, true, true)]
    public void Natural_local_repair_is_validated_without_static_HP_edges(int type, bool active, bool hot)
        => new LocalRepairFixture(type, active, hot).Check(f =>
        {
            var (reference, plan, _) = LocalRepairComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            LocalRepairComparisons.NoRepairEdges(f, plan);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Modifiers,
                e => e.SourceId == "module.rep" && e.EffectId == f.Effect);
            var module = f.Plan.Instances.Single(i => i.Id == "module.rep");
            Assert.Equal(7, module.CategoryId);
            Assert.Equal(f.Effect == 4 ? 40 : f.Effect == 26 ? 63 : 62, module.GroupId);
            Assert.Equal(active, f.Plan.DeclaredStates.Single(s => s.InstanceId == module.Id).Active);
            Assert.Equal(hot, module.Overheated);
            Assert.True(module.RequiredSkills.ContainsKey(f.Effect == 4 ? 3416 : 3393));
        });

    [Theory]
    [InlineData(399)] [InlineData(523)] [InlineData(524)]
    public void Generic_empty_declaration_cannot_fabricate_repair_runtime(int type)
        => new LocalRepairFixture(type).Check(f =>
        {
            f.Admit();
            var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.rep", f.Effect);
            Assert.Null(generic.Error); Assert.Empty(generic.Expansion!.Edges);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion.State);
            var denied = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("ship", 9, true)]);
            Assert.Null(denied.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, denied.Error!.Category);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); LocalRepairComparisons.NoRepairEdges(f, actual.Plan!);
        });

    [Fact]
    public void One_bit_difference_and_missing_graph_edge_are_hard_failures()
        => new LocalRepairFixture().Check(f =>
        {
            var (reference, plan, query) = LocalRepairComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => LocalRepairComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            var expansion = plan.Expansions.First(e => e.Edges.Count > 0);
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
                plan.Expansions.Where(e => !ReferenceEquals(e, expansion)).ToArray(), query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
        });
}
