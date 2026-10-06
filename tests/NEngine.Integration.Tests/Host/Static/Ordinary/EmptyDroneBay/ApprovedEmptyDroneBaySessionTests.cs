using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;

public sealed class ApprovedEmptyDroneBaySessionTests
{
    [Theory]
    [InlineData("natural")]
    [InlineData("range-upper")]
    [InlineData("range-over")]
    [InlineData("count-intmax")]
    [InlineData("count-intmax-plus-one")]
    [InlineData("final-zero")]
    [InlineData("final-minus-zero")]
    [InlineData("final-negative")]
    [InlineData("count-over-final-negative")]
    public void Approved_nine_controls_use_one_true_session_and_one_completion_in_both_modes(string id)
    {
        var fixture = new ApprovedEmptyDroneBayFixture(id);
        var admitted = EveFitInstanceAdmission.Compile(fixture.Input, fixture.Files.Admit());
        Assert.Null(admitted.Error); var instances = Assert.IsType<EveFitInstancePlan>(admitted.Plan);
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(instances, instances.Data);
        Assert.True(app.Succeeded); Assert.Empty(app.StateDiagnostics);
        var planning = EveOrdinaryQualificationPlanning.CreateWithGroupsWeaponTailsAndEmptyDroneBay(app, charge);
        Assert.Null(planning.Error); var plan = Assert.IsType<EveOrdinaryQualificationPlan>(planning.Plan);
        var old = EveOrdinaryQualificationPlanning.CreateWithGroupsWeaponTailsAndEmptyDroneResources(app, charge);
        Assert.Null(old.Error);
        Assert.Equal(old.Plan!.RootPlan.Roots, plan.RootPlan.Roots.Take(plan.RootPlan.Roots.Count - 3));
        Assert.Equal(old.Plan.RootPlan.ReloadSpans, plan.RootPlan.ReloadSpans);
        Assert.Equal(old.Plan.WeaponPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)),
            plan.WeaponPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)));
        Assert.Equal(old.Plan.TailPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)),
            plan.TailPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)));
        var graph = EveNativeGraphAdmission.CompileExpandedQualified(instances, instances.Data,
            app.Plan!.Expansions, DefaultBayChecks.Users, plan.RootPlan);
        Assert.Null(graph.Error); var query = Assert.IsType<AdmittedEveNativeQuery>(graph.Query);
        Assert.Same(plan.RootPlan, query.QualificationRootPlan); Assert.Same(instances, query.InstancePlan);
        foreach (var explain in new[] { false, true })
        {
            var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            Assert.Empty(session.Reads); Assert.False(session.IsCompleted);
            if (fixture.Overflow)
            {
                ApprovedEmptyDroneBayChecks.Overflow(fixture, () => EveOrdinaryQualification.Consume(plan, session),
                    explain ? "Compile" : "Analyze");
                Assert.Equal(plan.RootPlan.Roots.Count, session.Reads.Count);
                Assert.Equal(new[] { 352, 283, 1271, 458, 283, 1271 },
                    session.Reads.TakeLast(6).Select(r => r.Key.Attribute));
                Assert.Equal(ApprovedEmptyDroneBayFixture.Bits(fixture.Count),
                    session.Reads[^6].ValueBits!.Value.ToString("x16"));
                var suffix = session.Reads.TakeLast(6).ToArray();
                Assert.Equal(new int?[] { null, 9, 128, 1, 9, 128 },
                    suffix.Select(r => r.Source.Definition.UnitId));
                Assert.Equal(ApprovedEmptyDroneBayFixture.Bits(fixture.Range),
                    suffix[3].ValueBits!.Value.ToString("x16"));
                for (var i = 0; i < suffix.Length; i++)
                {
                    Assert.Equal(plan.RootPlan.Roots.Count - 6 + i, suffix[i].ReadIndex);
                    Assert.Equal(plan.RootPlan.Roots.Count - 6 + i, suffix[i].PlanOrdinal);
                }
                Assert.NotSame(suffix[1], suffix[4]); Assert.Equal(suffix[1].Slot, suffix[4].Slot);
                Assert.NotSame(suffix[2], suffix[5]); Assert.Equal(suffix[2].Slot, suffix[5].Slot);
                Assert.Same(suffix[1].Source.BaseSource, suffix[4].Source.BaseSource);
                Assert.Same(suffix[2].Source.BaseSource, suffix[5].Source.BaseSource);
                Assert.False(session.IsCompleted); Close(session, explain, false); continue;
            }
            var result = EveOrdinaryQualification.Consume(plan, session);
            Assert.Same(plan, result.Plan); Assert.False(session.IsCompleted);
            ApprovedEmptyDroneBayChecks.Local(fixture, result);
            Assert.Equal(!fixture.Rejected, result.PermitsUserReads);
            Assert.Equal(result.Reads.Count, session.Reads.Count);
            for (var i = 0; i < result.Reads.Count; i++) Assert.Same(session.Reads[i], result.Reads[i]);
            if (fixture.Rejected) Assert.Null(result.DroneBay);
            else
            {
                var expected = fixture.Observed["Analysis"]!["DroneBay"]!; var bay = result.DroneBay!;
                Assert.Equal(expected["MaximumActive"]!.GetValue<int>(), bay.MaximumActive);
                ApprovedEmptyDroneBayChecks.Bits(expected["ControlRangeMeters"], bay.ControlRangeMeters);
                ApprovedEmptyDroneBayChecks.Bits(expected["CapacityCubicMeters"], bay.CapacityCubicMeters);
                ApprovedEmptyDroneBayChecks.Bits(expected["BandwidthMegabitsPerSecond"],
                    bay.BandwidthMegabitsPerSecond);
            }
            Close(session, explain, result.PermitsUserReads);
            for (var i = 0; i < result.Reads.Count; i++) Assert.Same(session.Reads[i], result.Reads[i]);
        }
    }

    private static void Close(EveNativeQualificationSession session, bool explain, bool release)
    {
        if (explain)
        {
            var completion = session.CompleteUserExplanation(release);
            Assert.Same(completion, session.CompleteUserExplanation(release));
            Assert.Equal(release ? 3 : 0, completion.Reads.Count);
        }
        else
        {
            var completion = session.CompleteUserEvaluation(release);
            Assert.Same(completion, session.CompleteUserEvaluation(release));
            Assert.Equal(release ? 3 : 0, completion.CompletedRootIndices.Count);
        }
        Assert.True(session.IsCompleted);
        Assert.Throws<InvalidOperationException>(() => session.ReadNextQualificationRoot());
    }
}
