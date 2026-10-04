using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;
using static NEngine.Integration.Tests.NativeFitting.GroupQualification.GroupQualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.GroupQualification;

public sealed class GroupQualificationTests
{
    public static IEnumerable<object[]> Cases => GroupCases.All.SelectMany(c =>
        new[] { new object[] { c.Id, false }, new object[] { c.Id, true } });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Frozen_fields_bits_order_and_real_state_rejection(string id, bool explain)
    {
        var c = GroupCases.All.Single(c => c.Id == id);
        var request = GroupCases.Request(c);
        using var f = new EffectFixture(GroupCases.Files(c, []), request);
        var expected = Frozen("expected", id);
        var control = Frozen("controls", id);
        Equal(control["AlteredInput"], request);
        Assert.Equal(control["InputSha256"]!.GetValue<string>(), f.Plan.InputSha256);
        Assert.Equal(control["SubsetSha256"]!.GetValue<string>(), f.Plan.SubsetSha256);
        var observed = GroupCapture.Observe(f, request, out var full);
        Equal(expected, observed); Assert.NotNull(JsonNode.Parse(full));
        var app = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
        var planned = EveOrdinaryQualificationPlanning.CreateWithGroups(app);
        if (c.InvalidActive)
        {
            Assert.False(app.Succeeded); Assert.Null(app.Plan); Assert.Null(planned.Plan);
            Assert.Equal(EveOrdinaryQualificationPlanningFailure.ApplicationRejected, planned.Error!.Category);
            Assert.Contains("MODULE_ACTIVE_NOT_APPLICABLE", full, StringComparison.Ordinal);
            Assert.Contains("ACTIVE_GROUP_LIMIT", full, StringComparison.Ordinal);
            return;
        }
        Assert.Null(app.Error); Assert.Null(planned.Error);
        var plan = Assert.IsType<EveOrdinaryQualificationPlan>(planned.Plan);
        var sources = expected["Sources"]!;
        var order = new List<string>();
        foreach (var slot in plan.Slots)
        {
            order.Add("ship/" + slot.CapacityAttributeId);
            if (slot.Slot != EveInstallationSlot.Rig) continue;
            order.Add("ship/" + plan.RigSize!.Record.Id);
            order.Add(slot.Origin.Module.Id + "/" + plan.RigSize.Record.Id);
        }
        order.AddRange(sources["RuleReadOrder"]!.AsArray().Select(r => r!.GetValue<string>()));
        order.AddRange(["ship/49", "ship/48", "ship/15", "ship/11"]);
        order.AddRange(plan.Slots.Where(s => s.Slot == EveInstallationSlot.Rig)
            .Select(s => s.Origin.Module.Id + "/1153"));
        order.Add("ship/1132");
        Assert.Equal(order, plan.RootPlan.Roots.Select(r => r.ItemId + "/" + r.AttributeId));
        Equal(sources["Groups"], Serialize(plan.GroupPlan!.Groups.Select(g => new
        {
            g.GroupId, InputIds = g.Ranges[0].Members.Select(m => m.InstanceId),
            Quantity = Keys(g.Ranges[0]), Online = Keys(g.Ranges[1]), Active = Keys(g.Ranges[2]),
        })));
        foreach (var pair in plan.GroupPlan.Hardpoints.Zip(sources["Hardpoints"]!.AsArray()))
        {
            Assert.Equal(pair.Second!["FittedInputOrder"]!.AsArray().Select(n => n!.GetValue<string>()),
                pair.First.Members.Select(m => m.Origin.InstanceId));
            foreach (var member in pair.First.Members)
            {
                Assert.Same(plan.Slots.Single(s => s.Origin == member.Origin).Origin, member.Origin);
                Assert.Same(f.Data.Effects.Single(e => e.Record.Id == member.MarkerReference.EffectId),
                    member.MarkerSource);
                Assert.Contains(member.MarkerReference, member.Origin.TypeDogma!.Effects);
            }
        }
        var query = Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        Assert.Empty(session.Reads);
        var result = EveOrdinaryQualification.Consume(plan, session);
        Compare(expected, result); OrdinaryAssertions.Pending(f.Plan);
        Assert.Equal(session.Reads, result.Reads);
        for (var i = 0; i < result.Reads.Count; i++)
        { Assert.Equal(i, result.Reads[i].ReadIndex); Assert.Same(session.Reads[i], result.Reads[i]); }
        var explanation = explain ? session.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = explanation?.Evaluation ?? session.CompleteUserEvaluation(result.PermitsUserReads);
        if (result.PermitsUserReads) Assert.Equal(new[] { 0, 1 }, evaluation.CompletedRootIndices);
        else
        {
            Assert.Empty(evaluation.CompletedRootIndices);
            Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
            if (explanation is not null) Assert.Empty(explanation.Reads);
        }
        Assert.Equal(-1, evaluation.FirstFaultIndex); Assert.True(session.IsCompleted);
    }

    private static IEnumerable<string> Keys(EveOrdinaryGroupRangePlan range)
        => range.Members.Select(m => m.Module.Id + "/" + range.AttributeId);
}
