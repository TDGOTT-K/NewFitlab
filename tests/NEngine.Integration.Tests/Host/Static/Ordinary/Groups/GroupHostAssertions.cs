using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Groups;

internal static class GroupHostAssertions
{
    internal static void Plan(EveOrdinaryQualificationPlan plan, JsonNode sources)
        => Plan(plan, sources, Array.Empty<string>());

    internal static void Plan(EveOrdinaryQualificationPlan plan, JsonNode sources, IReadOnlyList<string> weaponTail)
    {
        var groups = Assert.IsType<EveOrdinaryGroupQualificationPlan>(plan.GroupPlan);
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
        order.AddRange(weaponTail);
        Assert.Equal(order.Count, plan.RootPlan.Roots.Count);
        Assert.Equal(order, plan.RootPlan.Roots.Select(r => r.ItemId + "/" + r.AttributeId));
        Equal(sources["Groups"], Serialize(groups.Groups.Select(g => new
        {
            g.GroupId, InputIds = g.Ranges[0].Members.Select(m => m.InstanceId),
            Quantity = Keys(g.Ranges[0]), Online = Keys(g.Ranges[1]), Active = Keys(g.Ranges[2]),
        })));
        Assert.Equal(2, groups.Hardpoints.Count);
        foreach (var pair in groups.Hardpoints.Zip(sources["Hardpoints"]!.AsArray()))
        {
            Assert.Equal(pair.Second!["FittedInputOrder"]!.AsArray().Select(n => n!.GetValue<string>()),
                pair.First.Members.Select(m => m.Origin.InstanceId));
            foreach (var member in pair.First.Members)
            {
                Assert.Same(plan.Slots.Single(s => s.Origin == member.Origin).Origin, member.Origin);
                Assert.Same(plan.InstancePlan.Data.Effects.Single(e => e.Record.Id == member.MarkerReference.EffectId),
                    member.MarkerSource);
                Assert.Contains(member.MarkerReference, member.Origin.TypeDogma!.Effects);
            }
            ExplanationAssertions.ReadOnly(pair.First.Members);
        }
        foreach (var group in groups.Groups)
        {
            ExplanationAssertions.ReadOnly(group.Ranges);
            foreach (var range in group.Ranges)
            {
                ExplanationAssertions.ReadOnly(range.Members);
                foreach (var member in range.Members)
                {
                    Assert.Same(plan.Slots.Single(s => s.Origin.Module.Id == member.Module.Id).Origin, member);
                    Assert.Same(plan.InstancePlan.Instances.Single(i => i.Id == member.Module.Id), member.Module);
                    Assert.Same(plan.InstancePlan.DeclaredStates.Single(s => s.InstanceId == member.Module.Id),
                        member.DeclaredState);
                }
            }
        }
        ExplanationAssertions.ReadOnly(groups.Groups); ExplanationAssertions.ReadOnly(groups.Hardpoints);
        ExplanationAssertions.ReadOnly(plan.RootPlan.Roots);
    }

    private static IEnumerable<string> Keys(EveOrdinaryGroupRangePlan range)
        => range.Members.Select(m => m.Module.Id + "/" + range.AttributeId);
}
