using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Groups;

public sealed class GroupHostFailureTests
{
    [Theory]
    [InlineData(101, false, false)] [InlineData(101, false, true)]
    [InlineData(1544, false, false)] [InlineData(1544, false, true)]
    [InlineData(978, false, false)] [InlineData(978, false, true)]
    [InlineData(763, false, false)] [InlineData(763, false, true)]
    [InlineData(1544, true, false)] [InlineData(1544, true, true)]
    public void Early_hardpoint_or_group_fault_wins_over_later_resource_unit_error(
        int attribute, bool unsupported, bool explain)
    {
        var c = new GroupCase("prefix", Quantity: 2, Online: 2, ActiveLimit: 1, ActiveCount: 3,
            Hardpoints: 2, BothMarkers: true);
        var files = GroupCases.Files(c, []);
        Change(files, "dogmaAttributes", attribute, row => row["minAttributeID"] = unsupported ? attribute : 1153);
        if (attribute == 978)
            Change(files, "attributes", attribute, row => row["minAttributeID"] = unsupported ? attribute : 1153);
        if (!unsupported) Change(files, "dogmaAttributes", 1153, row => row.Remove("defaultValue"));
        Change(files, "dogmaAttributes", 49, row => row["unitID"] = 107);
        using var f = new EffectFixture(files, GroupCases.Request(c));
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(GroupCases.Request(c));
        StaticAttributeQuery[] users = [new("bad", 49), new("ship", 999999), new("ship", 49)];
        var replay = explain ? service.ExplainOrdinaryInitialEvaluation(bytes, users) : null;
        var value = explain ? null : service.EvaluateOrdinary(bytes, users);
        var result = replay?.Qualification ?? value!.Qualification!;
        var plan = result.Plan;
        var evaluation = replay?.Explanation?.Evaluation ?? value!.Evaluation!;
        Assert.Equal(EveNativeStaticState.QualificationRejected, replay?.State ?? value!.State);
        NumericHostAssertions.Ownership(replay?.Application ?? value!.Application!,
            replay?.QualificationPlanning ?? value!.QualificationPlanning!, result,
            (replay?.GraphAdmission ?? value!.GraphAdmission)!.Query!, evaluation);
        var index = plan.RootPlan.Roots.ToList().FindIndex(r => r.AttributeId == attribute);
        var failure = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
        Assert.Equal(index, failure.ReadIndex);
        Assert.Equal(index + (unsupported ? 0 : 1), result.Reads.Count);
        Assert.Equal(plan.RootPlan.Roots[index].Key, failure.Attempt!.Key);
        Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
        Assert.Empty(result.Resources); Assert.Empty(result.Warnings);
        Assert.Contains(result.Diagnostics, d => d.Code == "SLOT_UNAVAILABLE");
        if (attribute != 101) Assert.Equal(2, result.Diagnostics.Count(d => d.Code == "HARDPOINT_LIMIT"));
        if (attribute is 978 or 763) Assert.Contains(result.Diagnostics, d => d.Code == "QUANTITY_LIMIT");
        if (attribute == 763) Assert.Contains(result.Diagnostics, d => d.Code == "ONLINE_GROUP_LIMIT");
        if (unsupported)
        {
            Assert.Equal(EveOrdinaryQualificationFailureKind.Unsupported, failure.Kind);
            Assert.Equal(GraphError.UnsupportedCycle, failure.Capability!.Error);
            Assert.Null(failure.Attempt.Slot); Assert.Null(failure.Attempt.Value);
            Assert.Equal(AttributeFault.None, failure.Attempt.Fault);
            Assert.DoesNotContain(failure.Attempt, result.Reads);
        }
        else
        {
            Assert.Equal(EveOrdinaryQualificationFailureKind.ReadFault, failure.Kind);
            Assert.Equal(AttributeFault.DefaultMissing, failure.Attempt.Fault);
            Assert.Same(failure.Attempt, result.Reads[^1]);
        }
        Assert.Equal(unsupported ? EveNativeQualificationStatus.Unsupported : EveNativeQualificationStatus.Faulted,
            evaluation.Qualification!.Status);
        Assert.Equal(plan.RootPlan.Roots.Take(result.Reads.Count).Select(r => r.Key),
            result.Reads.Select(r => r.Key));
        Assert.DoesNotContain(result.Reads, r => r.Key.Item == "ship" && r.Key.Attribute == 49);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(StaticQueryStatus.UnknownAttribute, evaluation.Results[1].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, evaluation.Results[2].Status);
        Assert.Empty(evaluation.CompletedRootIndices); Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (replay is not null) Assert.Empty(replay.Explanation!.Reads);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Resource_failures_keep_all_rule_diagnostics_but_never_partial_resources_or_warnings(
        bool unit, bool explain)
    {
        var c = new GroupCase("resource-prefix", Quantity: 2, Online: 2, ActiveLimit: 1,
            ActiveCount: 3, Hardpoints: 2, BothMarkers: true);
        var files = GroupCases.Files(c, []);
        Value(files, 587, 48, 1); Value(files, 587, 1132, -1);
        if (unit) Change(files, "dogmaAttributes", 15, row => row["unitID"] = 106);
        using var f = new EffectFixture(files, GroupCases.Request(c));
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(GroupCases.Request(c));
        StaticAttributeQuery[] users = [new("ship", 49), new("ship", 101)];
        var replay = explain ? service.ExplainOrdinaryInitialEvaluation(bytes, users) : null;
        var value = explain ? null : service.EvaluateOrdinary(bytes, users);
        var result = replay?.Qualification ?? value!.Qualification!;
        var plan = result.Plan;
        var evaluation = replay?.Explanation?.Evaluation ?? value!.Evaluation!;
        Assert.Equal(EveNativeStaticState.QualificationRejected, replay?.State ?? value!.State);
        Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
        WeaponTailHostOwnership.Check(replay?.Application ?? value!.Application!,
            replay?.QualificationPlanning ?? value!.QualificationPlanning!, result,
            (replay?.GraphAdmission ?? value!.GraphAdmission)!.Query!, evaluation);
        Assert.Equal(6, result.Diagnostics.Count); Assert.Empty(result.Resources); Assert.Empty(result.Warnings);
        var kind = unit ? EveOrdinaryQualificationFailureKind.Unit : EveOrdinaryQualificationFailureKind.ResourceValue;
        Assert.Equal(kind,
            result.Failure!.Kind);
        var oldEnd = NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification.FinalWeaponAssertions
            .Prefix(plan).Length;
        Assert.Equal("ship/1132", $"{plan.RootPlan.Roots[oldEnd - 1].ItemId}/"
            + plan.RootPlan.Roots[oldEnd - 1].AttributeId);
        Assert.Equal(oldEnd + 51 + 6, plan.RootPlan.Roots.Count);
        WeaponTailHostLayout.Plan(plan, replay?.ChargeValidation ?? value!.ChargeValidation!, GroupCases.Request(c));
        WeaponTailHostLayout.Actual(result, null);
        Assert.Empty(result.CompletedWeaponChecks);
        Assert.Empty(result.CompletedMissileFlights); Assert.Empty(result.CompletedWeaponTails);
        if (unit)
        {
            Assert.Equal("ship/15", result.Failure.Message);
            var count = result.Reads.Count;
            Assert.Equal(oldEnd - 2, count);
            Assert.Equal(count - 1, result.Failure.ReadIndex);
            Assert.Same(result.Reads[^1], result.Failure.Attempt);
        }
        else
        {
            Assert.Equal("calibration", result.Failure.Message);
            Assert.Equal(oldEnd, result.Reads.Count);
            Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.ReadIndex);
        }
        Assert.Empty(evaluation.CompletedRootIndices); Assert.Equal(-1, evaluation.FirstFaultIndex);
        Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        Assert.Equal(EveNativeQualificationStatus.BlockedByConsumer, evaluation.Qualification!.Status);
        if (replay is not null) Assert.Empty(replay.Explanation!.Reads);
    }
}
