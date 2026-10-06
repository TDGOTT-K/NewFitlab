using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

public sealed class NullifierTests
{
    [Theory]
    [InlineData(58919, false)] [InlineData(58919, true)]
    [InlineData(58972, false)] [InlineData(58972, true)]
    public void Natural_entries_preserve_all_roots_bits_AST_and_exact_trusted_edge(int type, bool active)
        => new NullifierFixture(type, active).Check(f =>
        {
            var (reference, plan, _) = NullifierComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            Assert.True(reference.Analysis.StaticCoverageComplete);
            Assert.Equal(active ? 222 : 220, reference.Snapshot!.EvaluationKeys.Count);
            NullifierComparisons.NullifierEdges(f, plan, active);
            var projection = reference.Analysis.Nullifiers["nullifier"];
            Assert.Equal(active, projection.Active); Assert.Equal(type, projection.TypeId);
            StaticDataFixture.Bits(type == 58919 ? 10d : 15d, projection.DurationSeconds);
            StaticDataFixture.Bits(type == 58919 ? 100d : 150d, projection.ReactivationDelaySeconds);
            if (active) StaticDataFixture.Bits(1d, reference.BaseTraces!["ship/1538"].Value);
            else Assert.DoesNotContain("ship/1538", reference.Snapshot.EvaluationKeys);
        });

    [Theory]
    [InlineData(58919)] [InlineData(58972)]
    public void Inactive_omitted_public_root_and_explicit_default_policy_are_separate(int type)
        => new NullifierFixture(type, false).Check(f =>
        {
            var (reference, plan, _) = NullifierComparisons.Compare(f);
            Assert.DoesNotContain("ship/1538", reference.Snapshot!.EvaluationKeys);
            var result = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, plan.Expansions,
                [new("ship", 1538), new("ship", 1538, true)]);
            Assert.Null(result.Error); var values = result.Query!.Evaluate().Results;
            Assert.Equal(StaticQueryStatus.DefaultNotAllowed, values[0].Status); Assert.Null(values[0].ValueBits);
            Assert.Equal(StaticQueryStatus.Success, values[1].Status);
            var trace = new DogmaEvaluator(reference.Snapshot.Graph).Evaluate("ship", 1538);
            Assert.Equal("declared_dogma_default", trace.Origin); Assert.Equal(trace.Origin, values[1].Origin);
            StaticDataFixture.Bits(trace.Value, values[1].Value);
        });

    [Fact]
    public void Generic_declarative_ID_and_penalty_do_not_replace_trusted_nullifier_edge()
        => new NullifierFixture().Check(f =>
        {
            var (reference, plan, query) = NullifierComparisons.Compare(f);
            var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.nullifier", 8117);
            Assert.Null(generic.Error); var edge = Assert.Single(generic.Expansion!.Edges);
            Assert.Equal("module.nullifier.8117.0.ship", edge.Id); Assert.True(edge.PenaltyEligible);
            var replaced = plan.Expansions.Select(e => e.EffectId == 8117 ? generic.Expansion : e).ToArray();
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, replaced, query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
        });

    [Fact]
    public void Missing_declaration_retains_generic_requires_adapter_rejection()
        => new NullifierFixture().Check(f =>
        {
            f.Edit("dogmaEffects", 8117, r => r["modifierInfo"] = new System.Text.Json.Nodes.JsonArray());
            f.Admit(); var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.nullifier", 8117);
            Assert.Null(generic.Error);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion!.State);
            Assert.Empty(generic.Expansion.Edges);
            var denied = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("ship", 1538, true)]);
            Assert.Null(denied.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, denied.Error!.Category);
        });

    [Fact]
    public void One_changed_bit_and_missing_nullifier_edge_are_hard_comparison_failures()
        => new NullifierFixture().Check(f =>
        {
            var (reference, plan, query) = NullifierComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            changed[0] = changed[0] with
                { Value = BitConverter.Int64BitsToDouble(changed[0].ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => NullifierComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
                plan.Expansions.Where(e => e.EffectId != 8117).ToArray(), query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
        });
}
