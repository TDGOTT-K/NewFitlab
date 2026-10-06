using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MiningSources;

public sealed class MiningHostTests
{
    [Theory]
    [InlineData(483, false)] [InlineData(483, true)] [InlineData(17482, false)] [InlineData(17482, true)]
    [InlineData(25266, false)] [InlineData(25266, true)]
    public void Active_invalid_mining_is_rejected_before_graph_or_evaluation(int type, bool explain)
        => new MiningFixture(type).Check(f =>
        {
            f.Edit("dogmaEffects", f.Effect, r => r["modifierInfo"] = new System.Text.Json.Nodes.JsonArray());
            f.Admit(); var reference = f.Observe(); Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            var service = new EveNativeStaticService(f.Data);
            if (explain)
            {
                var result = service.ExplainOrdinaryInitialEvaluation(f.Input, [new("ship", 9, true)]);
                Assert.Equal(EveNativeStaticState.ApplicationRejected, result.State); f.Actual = result.Application;
                Assert.Null(result.GraphAdmission); Assert.Null(result.Explanation); Assert.Null(result.Qualification);
            }
            else
            {
                var result = service.EvaluateOrdinary(f.Input, [new("ship", 9, true)]);
                Assert.Equal(EveNativeStaticState.ApplicationRejected, result.State); f.Actual = result.Application;
                Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation); Assert.Null(result.Qualification);
            }
            Assert.Null(f.Actual!.Plan); Assert.Equal("STATIC_UTILITY_EFFECT", f.Actual.Error!.Code);
            Assert.Equal(MiningBoundaryTests.Wrapper, f.Actual.Error.Declaration!.Detail);
            MiningComparisons.Coverage(reference.Analysis, f.Actual);
        });

    [Theory]
    [InlineData(483, true, false)] [InlineData(483, true, true)]
    [InlineData(483, false, false)] [InlineData(483, false, true)]
    [InlineData(17482, true, false)] [InlineData(17482, true, true)]
    [InlineData(17482, false, false)] [InlineData(17482, false, true)]
    [InlineData(25266, true, false)] [InlineData(25266, true, true)]
    [InlineData(25266, false, false)] [InlineData(25266, false, true)]
    public void Default_scope6_both_modes_preserve_all_roots(int type, bool active, bool explain)
        => new MiningFixture(type, active).Check(f =>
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
                MiningComparisons.Coverage(reference.Analysis, f.Actual!);
                MiningComparisons.Evaluation(reference, query, evaluation);
                ReferenceProjection.Edges(reference.Snapshot, query);
                completed.AddRange(query.Queries.Select(q => q.ItemId + "/" + q.AttributeId));
                MiningComparisons.NoMiningEdges(f, f.Actual!.Plan!, active
                    ? EveOrdinaryEffectState.OutsideStaticProjection : EveOrdinaryEffectState.InactiveState);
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
