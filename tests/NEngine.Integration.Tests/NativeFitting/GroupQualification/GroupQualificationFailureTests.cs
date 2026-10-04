using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.GroupQualification;

public sealed class GroupQualificationFailureTests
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
        var plan = GroupQualificationFixture.Plan(f);
        var query = Query(plan, [new("bad", 49), new("ship", 999999), new("ship", 49)]);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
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
        var replay = explain ? session.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = replay?.Evaluation ?? session.CompleteUserEvaluation(result.PermitsUserReads);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(StaticQueryStatus.UnknownAttribute, evaluation.Results[1].Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, evaluation.Results[2].Status);
        Assert.Empty(evaluation.CompletedRootIndices); Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (replay is not null) Assert.Empty(replay.Reads);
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
        var plan = GroupQualificationFixture.Plan(f); var query = Query(plan);
        var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(6, result.Diagnostics.Count); Assert.Empty(result.Resources); Assert.Empty(result.Warnings);
        var kind = unit ? EveOrdinaryQualificationFailureKind.Unit : EveOrdinaryQualificationFailureKind.ResourceValue;
        Assert.Equal(kind,
            result.Failure!.Kind);
        if (unit)
        {
            Assert.Equal("ship/15", result.Failure.Message);
            var count = result.Reads.Count;
            Assert.Equal(plan.RootPlan.Roots.Count - 2, count);
            s.ReadNextQualificationRoot(); Assert.Equal(count, result.Reads.Count);
            Assert.Equal(count + 1, s.Reads.Count);
        }
        else
        {
            Assert.Equal("calibration", result.Failure.Message);
            Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
            Assert.Null(result.Failure.Attempt); Assert.Null(result.Failure.ReadIndex);
        }
        if (explain) Assert.Empty(s.CompleteUserExplanation(false).Reads);
        else Assert.Empty(s.CompleteUserEvaluation(false).CompletedRootIndices);
    }
}
