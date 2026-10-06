using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.RemoteSensorBoost;

public sealed class RemoteSensorBoostHostTests
{
    [Theory]
    [InlineData(29009, false)] [InlineData(29009, true)]
    [InlineData(29011, false)] [InlineData(29011, true)]
    [InlineData(41155, false)] [InlineData(41155, true)]
    public void Script_loaded_sources_keep_the_ordinary_charge_barrier(int script, bool explain)
        => new RemoteSensorBoostFixture().Check(f =>
        {
            f.LoadCharge(script); f.Admit(); var service = new EveNativeStaticService(f.Data);
            EveOrdinaryChargeResult charge;
            if (explain)
            {
                var result = service.ExplainOrdinaryInitialEvaluation(f.Input, [new("ship", 9, true)]);
                Assert.Equal(EveNativeStaticState.ChargeRejected, result.State); charge = result.ChargeValidation!;
                Assert.Null(result.Application); Assert.Null(result.GraphAdmission); Assert.Null(result.Explanation);
                Assert.Null(result.Qualification);
            }
            else
            {
                var result = service.EvaluateOrdinary(f.Input, [new("ship", 9, true)]);
                Assert.Equal(EveNativeStaticState.ChargeRejected, result.State); charge = result.ChargeValidation!;
                Assert.Null(result.Application); Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation);
                Assert.Null(result.Qualification);
            }
            Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", charge.Failure!.Code);
            Assert.NotEqual(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        });

    [Theory]
    [InlineData(1963, true, false)] [InlineData(1963, true, true)]
    [InlineData(1963, false, false)] [InlineData(1963, false, true)]
    [InlineData(1964, true, false)] [InlineData(1964, true, true)]
    [InlineData(1964, false, false)] [InlineData(1964, false, true)]
    public void Default_scope6_both_modes_preserve_all_roots(int type, bool active, bool explain)
        => new RemoteSensorBoostFixture(type, active).Check(f =>
        {
            f.Admit(); var reference = f.Observe(); Assert.Null(reference.Failure);
            var service = new EveNativeStaticService(f.Data); var completed = new List<string>();
            foreach (var batch in reference.Snapshot!.EvaluationKeys.Select(FrozenFitReference.Root).Chunk(256))
            {
                EveOrdinaryQualificationResult qualification; AdmittedEveNativeQuery query;
                EveNativeQueryEvaluation evaluation;
                if (explain)
                {
                    var result = service.ExplainOrdinaryInitialEvaluation(f.Input, batch);
                    f.Actual = result.Application; Assert.Equal(EveNativeStaticState.Evaluated, result.State);
                    query = result.GraphAdmission!.Query!; evaluation = result.Explanation!.Evaluation;
                    qualification = result.Qualification!; Assert.Same(query, result.Explanation.Query);
                    Assert.Equal(batch.Length, result.Explanation.Reads.Count);
                }
                else
                {
                    var result = service.EvaluateOrdinary(f.Input, batch); f.Actual = result.Application;
                    Assert.Equal(EveNativeStaticState.Evaluated, result.State);
                    query = result.GraphAdmission!.Query!; evaluation = result.Evaluation!;
                    qualification = result.Qualification!;
                }
                RemoteSensorBoostComparisons.Coverage(reference.Analysis, f.Actual!);
                RemoteSensorBoostComparisons.Evaluation(reference, query, evaluation);
                ReferenceProjection.Edges(reference.Snapshot, query);
                completed.AddRange(query.Queries.Select(q => q.ItemId + "/" + q.AttributeId));
                RemoteSensorBoostComparisons.NoTargetEdges(f, f.Actual!.Plan!);
                Assert.Equal(StaticDataFixture.Hash(f.Input), query.InputSha256);
                Assert.Equal(f.Data.Binding, query.Binding); Assert.Equal(f.Data.SubsetSha256, query.SubsetSha256);
                Assert.Equal(f.Data.SourceManifestSha256, query.SourceManifestSha256);
                Assert.Equal(6, (int)qualification.Scope); Assert.True(qualification.PermitsUserReads);
                Assert.Null(qualification.Failure); Assert.Empty(qualification.Diagnostics);
                Assert.Empty(qualification.Warnings);
                Assert.Equal(reference.Analysis.Resources.Count, qualification.Resources.Count);
                for (var i = 0; i < qualification.Resources.Count; i++)
                {
                    var expected = reference.Analysis.Resources[i]; var actual = qualification.Resources[i];
                    Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.Unit, actual.Unit);
                    StaticDataFixture.Bits(expected.Used, actual.Used);
                    StaticDataFixture.Bits(expected.Capacity, actual.Capacity);
                    StaticDataFixture.Bits(expected.Remaining, actual.Remaining);
                    Assert.Equal(expected.WithinCapacity, actual.WithinCapacity); Assert.NotEmpty(actual.Sources);
                }
                Assert.IsType<EveOrdinaryEmptyDroneBay>(qualification.DroneBay);
            }
            Assert.Equal(reference.Snapshot.EvaluationKeys, completed);
        });
}
