using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CloakingSkill;

public sealed class CloakingSkillHostTests
{
    [Theory]
    [InlineData("natural-no-target", false)] [InlineData("natural-no-target", true)]
    [InlineData("natural-single", false)] [InlineData("natural-single", true)]
    [InlineData("natural-two-targets", false)] [InlineData("natural-two-targets", true)]
    public void Default_scope6_both_modes_compare_all_public_user_roots_and_qualification(string name, bool explain)
    {
        var f = new CloakingSkillFixture(name); f.Admit(); var observed = new CloakingSkillReference(f).Observe();
        var roots = observed.Snapshot!.EvaluationKeys.Select(FrozenFitReference.Root).ToArray();
        var service = new EveNativeStaticService(f.Data);
        EveOrdinaryQualificationResult q; AdmittedEveNativeQuery query; EveNativeQueryEvaluation evaluation;
        if (explain)
        {
            var result = service.ExplainOrdinaryInitialEvaluation(f.Input, roots);
            Assert.Equal(EveNativeStaticState.Evaluated, result.State);
            Assert.Same(result.GraphAdmission!.Query, result.Explanation!.Query);
            query = result.GraphAdmission.Query!; evaluation = result.Explanation.Evaluation; q = result.Qualification!;
            File.WriteAllBytes(Path.Combine(f.Output, "host-explanation-output.json"),
                EveOrdinaryStaticExplanationOutput.Serialize(result));
            Assert.Equal(roots.Length, result.Explanation.Reads.Count);
            CloakingSkillChecks.Coverage(observed.Analysis, result.Application!);
        }
        else
        {
            var result = service.EvaluateOrdinary(f.Input, roots);
            Assert.Equal(EveNativeStaticState.Evaluated, result.State);
            query = result.GraphAdmission!.Query!; evaluation = result.Evaluation!; q = result.Qualification!;
            File.WriteAllBytes(Path.Combine(f.Output, "host-output.json"), EveOrdinaryStaticOutput.Serialize(result));
            CloakingSkillChecks.Coverage(observed.Analysis, result.Application!);
        }
        CloakingSkillChecks.Roots(observed, query, evaluation);
        ReferenceProjection.Edges(observed.Snapshot, query); CloakingSkillIdentity.Graph(query.InstancePlan, query);
        Assert.Equal(6, (int)q.Scope); Assert.True(q.PermitsUserReads); Assert.Null(q.Failure);
        Assert.Empty(q.Diagnostics); Assert.Empty(q.Warnings); Assert.NotNull(q.DroneBay);
        Assert.Equal(new[] { 352, 283, 1271, 458, 283, 1271 }, q.Reads.TakeLast(6).Select(r => r.Key.Attribute));
        Assert.Equal(observed.Analysis.Resources.Count, q.Resources.Count);
        for (var i = 0; i < q.Resources.Count; i++)
        {
            var expected = observed.Analysis.Resources[i]; var actual = q.Resources[i];
            Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.Unit, actual.Unit);
            StaticDataFixture.Bits(expected.Used, actual.Used);
            StaticDataFixture.Bits(expected.Capacity, actual.Capacity);
            StaticDataFixture.Bits(expected.Remaining, actual.Remaining);
            Assert.Equal(expected.WithinCapacity, actual.WithinCapacity); Assert.NotEmpty(actual.Sources);
        }
        StaticDataFixture.Bits(observed.Analysis.DroneBay!.ControlRangeMeters, q.DroneBay!.ControlRangeMeters);
        StaticDataFixture.Bits(observed.Analysis.DroneBay.CapacityCubicMeters, q.DroneBay.CapacityCubicMeters);
        StaticDataFixture.Bits(observed.Analysis.DroneBay.BandwidthMegabitsPerSecond,
            q.DroneBay.BandwidthMegabitsPerSecond);
        Assert.Equal(observed.Analysis.DroneBay.MaximumActive, q.DroneBay.MaximumActive);
        CloakingSkillReference.Save(f.Output, "host-qualification.json", q, f.Data);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Failure_no_plan_retains_full_application_and_releases_no_graph_or_users(bool explain)
    {
        var f = new CloakingSkillFixture(); f.Edit("dogmaEffects", 848, r => r["name"] = "wrong-name");
        f.Admit(); var observed = new CloakingSkillReference(f).Observe();
        var service = new EveNativeStaticService(f.Data); EveOrdinaryEffectResult application;
        if (explain)
        {
            var r = service.ExplainOrdinaryInitialEvaluation(f.Input, [new("module.cloak1", 560, true)]);
            Assert.Equal(EveNativeStaticState.ApplicationRejected, r.State); application = r.Application!;
            Assert.Null(r.GraphAdmission); Assert.Null(r.Explanation); Assert.Null(r.Qualification);
            File.WriteAllBytes(Path.Combine(f.Output, "host-failure-explanation.json"),
                EveOrdinaryStaticExplanationOutput.Serialize(r));
        }
        else
        {
            var r = service.EvaluateOrdinary(f.Input, [new("module.cloak1", 560, true)]);
            Assert.Equal(EveNativeStaticState.ApplicationRejected, r.State); application = r.Application!;
            Assert.Null(r.GraphAdmission); Assert.Null(r.Evaluation); Assert.Null(r.Qualification);
            File.WriteAllBytes(Path.Combine(f.Output, "host-failure.json"), EveOrdinaryStaticOutput.Serialize(r));
        }
        Assert.Null(application.Plan); Assert.Equal("EVE_CLOAK_SKILL_METADATA", application.Error!.Code);
        CloakingSkillChecks.Coverage(observed.Analysis, application);
    }
}
