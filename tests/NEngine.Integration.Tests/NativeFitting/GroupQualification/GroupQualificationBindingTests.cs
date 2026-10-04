using System.Reflection;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.GroupQualification;

public sealed class GroupQualificationBindingTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Only_original_binding_and_fresh_session_can_be_consumed(bool explain)
    {
        var c = GroupCases.All[0];
        using var f = new EffectFixture(GroupCases.Files(c, []), GroupCases.Request(c));
        var plan = GroupQualificationFixture.Plan(f);
        var otherRoots = EveNativeQualificationRootAdmission.Admit(f.Plan, plan.RootPlan.Roots).Plan!;
        Assert.Equal(plan.RootPlan.RootPlanSha256, otherRoots.RootPlanSha256);
        Reject(Query(plan, roots: otherRoots)); Reject(Query(plan, expansions: []));
        using var other = new EffectFixture(GroupCases.Files(c, []), GroupCases.Request(c));
        var otherPlan = GroupQualificationFixture.Plan(other);
        Assert.Equal(plan.RootPlan.RootPlanSha256, otherPlan.RootPlan.RootPlanSha256);
        Reject(Query(otherPlan));
        var query = Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        session.ReadNextQualificationRoot();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionState, result.Failure!.Kind);
        Assert.Single(result.Reads); Assert.Single(session.Reads);
        if (explain) session.CompleteUserExplanation(false); else session.CompleteUserEvaluation(false);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionState,
            EveOrdinaryQualification.Consume(plan, session).Failure!.Kind);
        Assert.Single(session.Reads);

        void Reject(AdmittedEveNativeQuery q)
        {
            var s = explain ? q.BeginQualifiedExplanation() : q.BeginQualifiedEvaluation();
            var r = EveOrdinaryQualification.Consume(plan, s);
            Assert.Equal(EveOrdinaryQualificationFailureKind.SessionBinding, r.Failure!.Kind);
            Assert.Empty(r.Reads); Assert.Empty(s.Reads); Assert.False(r.PermitsUserReads);
            Assert.Empty(r.Resources); Assert.Empty(r.Warnings);
        }
    }

    [Fact]
    public void New_plan_is_closed_and_original_mode_and_application_objects_stay_unchanged()
    {
        var c = new GroupCase("ownership", ActiveCount: 2, OfflineLast: true, BothMarkers: true);
        using var f = new EffectFixture(GroupCases.Files(c, []), GroupCases.Request(c));
        var plan = GroupQualificationFixture.Plan(f);
        var original = EveOrdinaryQualificationPlanning.Create(plan.Application).Plan!;
        Assert.Null(original.GroupPlan);
        Assert.Same(original.Application, plan.Application); Assert.Same(original.Slots, plan.Slots);
        var s = Query(original).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(original, s);
        Assert.Equal(0, (int)result.Scope);
        Assert.Equal(1, (int)EveOrdinaryQualificationScope
            .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibration);
        s.CompleteUserEvaluation(result.PermitsUserReads);
        var groups = plan.GroupPlan!;
        Assert.Empty(typeof(EveOrdinaryGroupQualificationPlan).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryEquipmentGroupPlan).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryGroupRangePlan).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryHardpointPlan).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryHardpointMember).GetConstructors());
        ExplanationAssertions.ReadOnly(groups.Groups); ExplanationAssertions.ReadOnly(groups.Hardpoints);
        foreach (var group in groups.Groups)
        {
            ExplanationAssertions.ReadOnly(group.Ranges);
            foreach (var range in group.Ranges)
            {
                ExplanationAssertions.ReadOnly(range.Members);
                foreach (var member in range.Members)
                {
                    Assert.Same(plan.Slots.Single(slot => slot.Origin.Module.Id == member.Module.Id).Origin, member);
                    Assert.Same(f.Plan.Instances.Single(i => i.Id == member.Module.Id), member.Module);
                    Assert.Same(f.Plan.DeclaredStates.Single(d => d.InstanceId == member.Module.Id),
                        member.DeclaredState);
                }
            }
        }
        foreach (var hardpoint in groups.Hardpoints) ExplanationAssertions.ReadOnly(hardpoint.Members);
        var plain = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.InstallationMissing,
            EveOrdinaryQualificationPlanning.CreateWithGroups(plain).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ApplicationRejected,
            EveOrdinaryQualificationPlanning.CreateWithGroups(null!).Error!.Category);
    }

    [Fact]
    public void One_state_and_replay_preserve_repeated_roots_sources_and_user_indices()
    {
        var c = GroupCases.All[0];
        using var f = new EffectFixture(GroupCases.Files(c, []), GroupCases.Request(c));
        var plan = GroupQualificationFixture.Plan(f);
        var q = Query(plan, [new("bad", 49), new("ship", 101), new("module.gun1", 1544, true)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        var state = Assert.IsType<AttributeState>(Field(s, "state"));
        var replay = Field(e, "replay"); var count = state.RecomputeCount;
        var r = EveOrdinaryQualification.Consume(plan, s); var x = EveOrdinaryQualification.Consume(plan, e);
        Assert.True(r.PermitsUserReads); Assert.True(x.PermitsUserReads); Assert.Equal(r.Reads, x.Reads);
        var actual = s.CompleteUserEvaluation(r.PermitsUserReads);
        var explained = e.CompleteUserExplanation(x.PermitsUserReads);
        ServiceAssertions.Evaluation(actual, explained.Evaluation);
        Assert.Equal(new[] { 1, 2 }, actual.CompletedRootIndices);
        Assert.Equal(new[] { 0, 1 }, explained.Reads.Select(read => read.RootOrdinal));
        Assert.Same(state, Field(s, "state")); Assert.Same(replay, Field(e, "replay"));
        Assert.Equal(count, state.RecomputeCount);
        var duplicates = r.Reads.Where(read => read.Key.Item == "ship" && read.Key.Attribute == 14).ToArray();
        Assert.Equal(3, duplicates.Length); Assert.Single(duplicates.Select(read => read.Slot).Distinct());
        foreach (var read in r.Reads)
        {
            Assert.Same(s.Reads[read.ReadIndex], read);
            var slot = explained.Slots.Single(slot => slot.Key == read.Key);
            Assert.Same(slot.Item, read.Source.Item); Assert.Same(slot.Definition, read.Source.Definition);
            Assert.Same(slot.ExplicitValue, read.Source.ExplicitValue);
            Assert.Same(slot.BaseSource, read.Source.BaseSource);
        }
        foreach (var slot in explained.Slots)
        {
            Assert.Single(explained.Events, ev => ev.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && ev.ReplayEvent.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(explained.Events, ev => ev.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && ev.ReplayEvent.Kind == AttributeReplayKind.SlotEnd);
        }
        ExplanationAssertions.ReadOnly(r.Reads); ExplanationAssertions.ReadOnly(r.Resources);
        ExplanationAssertions.ReadOnly(r.Diagnostics); ExplanationAssertions.ReadOnly(r.Warnings);
        foreach (var row in r.Resources) ExplanationAssertions.ReadOnly(row.Sources);
        Assert.Same(actual, s.CompleteUserEvaluation(r.PermitsUserReads));
        Assert.Same(explained, e.CompleteUserExplanation(x.PermitsUserReads));
    }

    private static object? Field(EveNativeQualificationSession s, string name)
        => typeof(EveNativeQualificationSession).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(s);
}
