using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.LocalSensorBoost;

public sealed class LocalSensorTests
{
    [Theory]
    [InlineData(1973, true, false)] [InlineData(1952, true, false)]
    [InlineData(1973, true, true)] [InlineData(1952, true, true)]
    [InlineData(1973, false, false)] [InlineData(1952, false, false)]
    [InlineData(1973, false, true)] [InlineData(1952, false, true)]
    public void Natural_sensor_preserves_all_public_roots_and_original_state(int type, bool active, bool hot)
        => new LocalSensorFixture(type, active, hot).Check(f =>
        {
            var (reference, plan, _) = LocalSensorComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            var row = Assert.Single(plan.Coverage, c => c.EffectId == 2670);
            if (active) LocalSensorComparisons.SensorEdges(plan);
            else
            {
                Assert.Equal(EveOrdinaryEffectState.InactiveState, row.State); Assert.Null(row.TargetCount);
                Assert.DoesNotContain(plan.Expansions, e => e.EffectId == 2670);
                Assert.DoesNotContain(reference.Snapshot!.Graph.Modifiers, e => e.EffectId == 2670);
            }
            var module = f.Plan.Instances.Single(i => i.Id == "module.sensor");
            Assert.Equal(7, module.CategoryId); Assert.Equal(212, module.GroupId);
            Assert.True(module.RequiredSkills.ContainsKey(3428));
        });

    [Fact]
    public void Strict_comparators_reject_one_bit_and_missing_sensor_edges()
        => new LocalSensorFixture().Check(f =>
        {
            var (reference, plan, query) = LocalSensorComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => LocalSensorComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
                plan.Expansions.Where(e => e.EffectId != 2670).ToArray(), query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
            Assert.Equal(31, f.Data.Files.Count);
            Assert.Equal(StaticDataFixture.Hash(f.Input), plan.InputSha256);
        });
}
