using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CombatDroneSkillNoTargets;

public sealed class CombatDroneNoTargetReferenceTests
{
    [Theory]
    [InlineData(1, 5d)] [InlineData(3, 15d)] [InlineData(5, 25d)]
    public void Natural_empty_drones_keep_all_public_roots_and_one_146_scaling(int level, double final)
        => new CombatDroneNoTargetFixture(level).Check(f =>
        {
            var (reference, plan, query) = CombatDroneNoTargetComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            Assert.Equal(344, reference.Snapshot!.EvaluationKeys.Count);
            Assert.Equal(256, query.Queries.Count); CombatDroneNoTargetComparisons.Empty(plan);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Items, i => i.CategoryId == 18);
            Assert.DoesNotContain(reference.Snapshot.Graph.Modifiers, e => e.EffectId == 1730);
            StaticDataFixture.Bits(final, reference.BaseTraces!["skill.24241/292"].Value);
            var levelEdge = Assert.Single(reference.Snapshot.Graph.Modifiers,
                e => e.SourceId == "skill.24241" && e.EffectId == 146 && e.TargetAttribute == 292);
            Assert.Equal("skill.24241", levelEdge.TargetId); Assert.Equal(280, levelEdge.SourceAttribute);
            Assert.Equal(0, levelEdge.Operation); Assert.Null(levelEdge.Formula);
            Assert.Equal(105, f.Plan.Definitions.Single(d => d.Record.Id == 292).UnitId);
            Assert.Equal(1, f.Plan.Instances.Single(i => i.Id == "skill.24241").RequiredSkills[3436]);
            var old = JsonNode.Parse(CombatDroneNoTargetFixture.ReadQualified(
                "observations/natural-level" + level + "/analysis.json"));
            Assert.True(JsonNode.DeepEquals(old,
                JsonNode.Parse(CombatDroneNoTargetFixture.QualifiedJson(reference.Analysis))));
        });

    [Fact]
    public void Baseline_without_skill_retains_original_full_graph_and_roots()
        => new CombatDroneNoTargetFixture(0).Check(f =>
        {
            var (reference, plan, query) = CombatDroneNoTargetComparisons.Compare(f);
            Assert.Equal(330, reference.Snapshot!.EvaluationKeys.Count); Assert.Equal(256, query.Queries.Count);
            Assert.DoesNotContain(plan.Coverage, c => c.EffectId == 1730);
            Assert.DoesNotContain(plan.InstancePlan.Instances, i => i.TypeId == 24241);
        });

    [Fact]
    public void Strict_bit_and_graph_comparators_reject_real_different_values()
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            var (reference, _, query) = CombatDroneNoTargetComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => CombatDroneNoTargetComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            var missing = query.Expansions.Where(e => e.EffectId != 146).ToArray();
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, missing, query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
        });
}
