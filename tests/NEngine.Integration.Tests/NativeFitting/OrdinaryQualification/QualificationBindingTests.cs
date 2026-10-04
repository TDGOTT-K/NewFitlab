using System.Reflection;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.OrdinaryQualification;

public sealed class QualificationBindingTests
{
    [Fact]
    public void Planning_requires_successful_application_and_original_successful_installation()
    {
        var c = CalibrationCases.All[0];
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var plain = EveOrdinaryEffectApplication.Compile(f.Plan, f.Data);
        Assert.True(plain.Succeeded); Assert.Null(plain.InstallationValidation);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.InstallationMissing,
            EveOrdinaryQualificationPlanning.Create(plain).Error!.Category);
        var plan = Plan(f);
        Assert.Empty(typeof(EveOrdinaryQualificationPlan).GetConstructors());
        ExplanationAssertions.ReadOnly(plan.Slots); ExplanationAssertions.ReadOnly(plan.RootPlan.Roots);
        var original = plan.Application;
        var second = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(CalibrationCases.Request(c)), f.Data).Plan!;
        var otherCheck = EveOrdinaryInstallationValidation.Validate(second);
        Assert.Equal(f.Plan.InputSha256, second.InputSha256);
        var mismatch = Rebind(original, otherCheck);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.InstanceBinding,
            EveOrdinaryQualificationPlanning.Create(mismatch).Error!.Category);
        var rejectedRequest = CalibrationCases.Request(CalibrationCases.All.Single(x => x.Id == "rig-offline"));
        using var rejected = new EffectFixture(CalibrationCases.Files(c, []), rejectedRequest);
        var badCheck = EveOrdinaryInstallationValidation.Validate(rejected.Plan);
        Assert.False(badCheck.Succeeded); Assert.NotEmpty(badCheck.Slots);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.InstallationRejected,
            EveOrdinaryQualificationPlanning.Create(Rebind(original, badCheck)).Error!.Category);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.ApplicationRejected,
            EveOrdinaryQualificationPlanning.Create(null!).Error!.Category);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Same_hash_different_root_or_instance_and_wrong_expansions_are_rejected_without_reads(bool explain)
    {
        var c = CalibrationCases.All[0];
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var plan = Plan(f);
        var roots = EveNativeQualificationRootAdmission.Admit(f.Plan, plan.RootPlan.Roots).Plan!;
        Assert.Equal(plan.RootPlan.RootPlanSha256, roots.RootPlanSha256);
        Reject(Query(plan, roots: roots));
        using var second = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var other = Plan(second);
        Assert.Equal(plan.InstancePlan.InputSha256, other.InstancePlan.InputSha256);
        Assert.Equal(plan.RootPlan.RootPlanSha256, other.RootPlan.RootPlanSha256);
        Reject(Query(other));
        Reject(Query(plan, expansions: []));

        void Reject(AdmittedEveNativeQuery q)
        {
            var s = explain ? q.BeginQualifiedExplanation() : q.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, s);
            Assert.Equal(EveOrdinaryQualificationFailureKind.SessionBinding, result.Failure!.Kind);
            Assert.False(result.PermitsUserReads); Assert.False(result.IsComplete);
            Assert.Empty(s.Reads); Assert.Empty(result.Reads); Assert.False(s.IsCompleted);
            Assert.Empty(result.Resources); Assert.Empty(result.Warnings);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Closed_or_partly_consumed_session_is_not_rebuilt_or_drained(bool explain)
    {
        var c = CalibrationCases.All[0];
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var plan = Plan(f); var q = Query(plan);
        var s = explain ? q.BeginQualifiedExplanation() : q.BeginQualifiedEvaluation();
        s.ReadNextQualificationRoot();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionState, result.Failure!.Kind);
        Assert.Single(s.Reads); Assert.Single(result.Reads);
        if (explain) s.CompleteUserExplanation(false); else s.CompleteUserEvaluation(false);
        result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(EveOrdinaryQualificationFailureKind.SessionState, result.Failure!.Kind);
        Assert.Single(s.Reads); Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Duplicate_overlap_roots_use_one_state_and_one_replay_with_immutable_original_sources()
    {
        var c = CalibrationCases.All.Single(x => x.Id == "two-rig-exact");
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var plan = Plan(f); var q = Query(plan, [new("bad", 49), new("ship", 49), new("ship", 14)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        var state = Assert.IsType<AttributeState>(typeof(EveNativeQualificationSession)
            .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(s));
        var replay = typeof(EveNativeQualificationSession)
            .GetField("replay", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(e);
        var count = state.RecomputeCount;
        var actual = EveOrdinaryQualification.Consume(plan, s);
        var explained = EveOrdinaryQualification.Consume(plan, e);
        Assert.True(actual.PermitsUserReads); Assert.True(explained.PermitsUserReads);
        Assert.Equal(actual.Reads, explained.Reads);
        var result = s.CompleteUserEvaluation(actual.PermitsUserReads);
        var explanation = e.CompleteUserExplanation(explained.PermitsUserReads);
        ServiceAssertions.Evaluation(result, explanation.Evaluation);
        Assert.Equal(new[] { 1, 2 }, result.CompletedRootIndices);
        Assert.Equal(new[] { 0, 1 }, explanation.Reads.Select(r => r.RootOrdinal));
        Assert.Equal(count, state.RecomputeCount);
        Assert.Same(state, typeof(EveNativeQualificationSession)
            .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(s));
        Assert.Same(replay, typeof(EveNativeQualificationSession)
            .GetField("replay", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(e));
        var repeated = actual.Reads.Where(r => r.Key.Item == "ship" && r.Key.Attribute == 14).ToArray();
        Assert.True(repeated.Length > 1); Assert.Single(repeated.Select(r => r.Slot).Distinct());
        foreach (var r in actual.Reads)
        {
            Assert.Same(s.Reads[r.ReadIndex], r);
            var slot = explanation.Slots.Single(x => x.Key == r.Key);
            Assert.Same(slot.Item, r.Source.Item); Assert.Same(slot.Definition, r.Source.Definition);
            Assert.Same(slot.Unit, r.Source.Unit); Assert.Same(slot.ExplicitValue, r.Source.ExplicitValue);
            Assert.Same(slot.BaseSource, r.Source.BaseSource);
        }
        foreach (var slot in explanation.Slots)
        {
            Assert.Single(explanation.Events, ev => ev.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && ev.ReplayEvent.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(explanation.Events, ev => ev.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && ev.ReplayEvent.Kind == AttributeReplayKind.SlotEnd);
        }
        foreach (var resource in actual.Resources)
        {
            ExplanationAssertions.ReadOnly(resource.Sources);
            foreach (var source in resource.Sources) Assert.Same(s.Reads[source.ReadIndex], source);
        }
        ExplanationAssertions.ReadOnly(actual.Reads); ExplanationAssertions.ReadOnly(actual.Resources);
        ExplanationAssertions.ReadOnly(actual.Diagnostics); ExplanationAssertions.ReadOnly(actual.Warnings);
    }

    private static EveOrdinaryEffectResult Rebind(EveOrdinaryEffectResult original,
        EveInstallationValidationResult installation)
    {
        var constructor = typeof(EveOrdinaryEffectResult)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(c => c.GetParameters().Length == 6);
        return (EveOrdinaryEffectResult)constructor.Invoke([original.Plan, original.Error,
            original.Coverage.ToList(), original.SemanticBindings.ToList(), original.StateDiagnostics, installation]);
    }
}
