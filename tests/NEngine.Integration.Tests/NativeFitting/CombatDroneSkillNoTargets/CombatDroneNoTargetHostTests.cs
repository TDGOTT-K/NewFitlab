using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CombatDroneSkillNoTargets;

public sealed class CombatDroneNoTargetHostTests
{
    [Theory]
    [InlineData(1, false)] [InlineData(1, true)]
    [InlineData(3, false)] [InlineData(3, true)]
    [InlineData(5, false)] [InlineData(5, true)]
    public void Default_scope6_both_modes_match_all_public_roots_and_empty_bay(int level, bool explain)
        => new CombatDroneNoTargetFixture(level).Check(f =>
        {
            f.Admit(); var reference = f.Observe(); Assert.Null(reference.Failure);
            var roots = reference.Snapshot!.EvaluationKeys.Select(FrozenFitReference.Root).ToArray();
            var service = new EveNativeStaticService(f.Data);
            var completed = new List<string>();
            foreach (var batch in roots.Chunk(256))
            {
            EveOrdinaryQualificationResult qualification; AdmittedEveNativeQuery query;
            EveNativeQueryEvaluation evaluation;
            if (explain)
            {
                var result = service.ExplainOrdinaryInitialEvaluation(f.Input, batch); f.Actual = result.Application;
                Assert.Equal(EveNativeStaticState.Evaluated, result.State);
                query = result.GraphAdmission!.Query!; evaluation = result.Explanation!.Evaluation;
                qualification = result.Qualification!; Assert.Same(query, result.Explanation.Query);
                Assert.Equal(batch.Length, result.Explanation.Reads.Count);
                CombatDroneNoTargetComparisons.Coverage(reference.Analysis, result.Application!);
            }
            else
            {
                var result = service.EvaluateOrdinary(f.Input, batch); f.Actual = result.Application;
                Assert.Equal(EveNativeStaticState.Evaluated, result.State);
                query = result.GraphAdmission!.Query!; evaluation = result.Evaluation!;
                qualification = result.Qualification!;
                CombatDroneNoTargetComparisons.Coverage(reference.Analysis, result.Application!);
            }
            Assert.Equal(batch.Length, evaluation.Results.Count);
            completed.AddRange(query.Queries.Select(q => q.ItemId + "/" + q.AttributeId));
            CombatDroneNoTargetComparisons.Evaluation(reference, query, evaluation);
            ReferenceProjection.Edges(reference.Snapshot, query);
            CombatDroneNoTargetComparisons.Empty(f.Actual!.Plan!);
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
            var bay = Assert.IsType<EveOrdinaryEmptyDroneBay>(qualification.DroneBay);
            StaticDataFixture.Bits(reference.Analysis.DroneBay!.ControlRangeMeters, bay.ControlRangeMeters);
            StaticDataFixture.Bits(reference.Analysis.DroneBay.CapacityCubicMeters, bay.CapacityCubicMeters);
            StaticDataFixture.Bits(reference.Analysis.DroneBay.BandwidthMegabitsPerSecond,
                bay.BandwidthMegabitsPerSecond);
            Assert.Equal(reference.Analysis.DroneBay.MaximumActive, bay.MaximumActive);
            }
            Assert.Equal(344, completed.Count); Assert.Equal(reference.Snapshot.EvaluationKeys, completed);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_prerequisite_never_releases_partial_graph_or_user_values(bool explain)
        => new CombatDroneNoTargetFixture().Check(f =>
        {
            f.Request["skills"]!.AsObject().Remove("3436"); f.Admit(); var reference = f.Observe();
            Assert.Equal("EVE_COMPILE_COVERAGE", reference.Failure!.Code);
            var service = new EveNativeStaticService(f.Data);
            if (explain)
            {
                var result = service.ExplainOrdinaryInitialEvaluation(f.Input, [new("skill.24241", 292, true)]);
                f.Actual = result.Application; Assert.Equal(EveNativeStaticState.ApplicationRejected, result.State);
                Assert.Null(result.GraphAdmission); Assert.Null(result.Explanation); Assert.Null(result.Qualification);
            }
            else
            {
                var result = service.EvaluateOrdinary(f.Input, [new("skill.24241", 292, true)]);
                f.Actual = result.Application; Assert.Equal(EveNativeStaticState.ApplicationRejected, result.State);
                Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation); Assert.Null(result.Qualification);
            }
            Assert.Null(f.Actual!.Plan); Assert.Equal("SKILL_REQUIRED", f.Actual.Error!.Code);
            CombatDroneNoTargetComparisons.Coverage(reference.Analysis, f.Actual);
        });
}
