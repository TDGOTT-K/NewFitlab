using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;

public sealed class WeaponTailHostTests
{
    public static IEnumerable<object[]> Cases => MixedTailCases.All.SelectMany(c =>
        new[] { new object[] { c.Id, false }, new object[] { c.Id, true } });

    [Fact]
    public void Approved_complete_bundle_keeps_its_exact_manifest_and_historical_members()
    {
        Assert.Equal("f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786",
            StaticDataFixture.Hash(File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, "manifest.json"))));
        MixedTailBundle.Verify();
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Default_host_consumes_complete_tail_on_original_graph_and_publishes_once(string id, bool explain)
    {
        var c = MixedTailCases.All.Single(c => c.Id == id);
        var input = MixedTailCases.Input(c);
        var relative = "observations/cases/" + id + "/";
        Assert.Equal(File.ReadAllBytes(Path.Combine(MixedTailBundle.DirectoryPath, relative, "input.json")), input);
        var request = JsonNode.Parse(input)!.AsObject();
        var expected = MixedTailBundle.Read(relative + "observed.json");
        using var fixture = new WeaponFixture(MixedTailCases.Files(c, []), input);
        var service = new EveNativeStaticService(fixture.Data);
        StaticAttributeQuery[] users = [new("bad", 49), new("ship", 49), new("ship", 48)];
        var replay = explain ? service.ExplainOrdinaryInitialEvaluation(input, users) : null;
        var value = explain ? null : service.EvaluateOrdinary(input, users);
        var instances = replay?.InstanceAdmission ?? value!.InstanceAdmission;
        var app = replay?.Application ?? value!.Application!;
        var charge = replay?.ChargeValidation ?? value!.ChargeValidation!;
        var planning = replay?.QualificationPlanning ?? value!.QualificationPlanning!;
        var graph = replay?.GraphAdmission ?? value!.GraphAdmission!;
        var result = replay?.Qualification ?? value!.Qualification!;
        var explanation = replay?.Explanation;
        var evaluation = explanation?.Evaluation ?? value!.Evaluation!;
        Assert.True(instances.Succeeded); Assert.True(app.Succeeded); Assert.True(planning.Succeeded);
        Assert.True(graph.Succeeded); Assert.Same(instances.Plan, charge.Plan);
        OrdinaryAssertions.Identity(instances, app, graph.Query!);
        WeaponTailHostLayout.Plan(result.Plan, charge, request);
        WeaponTailHostOwnership.Check(app, planning, result, graph.Query!, evaluation);
        WeaponTailAssertions.Outcome(expected, result, 6);
        WeaponTailHostLayout.Actual(result, expected["Analysis"]);
        FinalWeaponAssertions.Sources(result, graph.Query!, expected["Analysis"], explanation);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, charge.Status);
        Assert.Equal(result.PermitsUserReads ? EveNativeStaticState.Evaluated
            : EveNativeStaticState.QualificationRejected, replay?.State ?? value!.State);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (result.PermitsUserReads)
        {
            NativeFitting.HullReference.HullJson.Equal(expected["Analysis"]!["Resources"],
                NativeFitting.OrdinaryQualification.QualificationFixture.Serialize(result.Resources.Select(r =>
                    new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })), "resources/full");
            Assert.Equal(new[] { 352, 283, 1271, 458, 283, 1271 },
                result.Reads.TakeLast(6).Select(r => r.Key.Attribute));
            Assert.Equal(new[] { 1, 2 }, evaluation.CompletedRootIndices);
            Assert.All(evaluation.Results.Skip(1), r => Assert.Equal(StaticQueryStatus.Success, r.Status));
            Assert.Equal(request["items"]!.AsArray().Select(i => i!["id"]!.GetValue<string>()),
                result.CompletedWeaponTails.Select(t => t.Installation.InstanceId));
            if (id == "final56-skip-raw1")
            {
                Assert.Equal(result.Plan.RootPlan.Roots.Count - 3, result.Reads.Count);
                var skipped = result.Plan.TailPlan!.Pairs[0];
                Assert.DoesNotContain(result.Reads, r => r.PlanOrdinal > skipped.RootOffset
                    && r.PlanOrdinal <= skipped.RootOffset + 3);
                var next = result.CompletedWeaponChecks[1].Reads[0];
                Assert.Equal(result.Plan.WeaponPlan!.Pairs[1].RootOffset, next.PlanOrdinal);
                Assert.Equal(next.PlanOrdinal - 3, next.ReadIndex);
                if (explanation is not null)
                {
                    var absent = skipped.Roots.Skip(1).Select(r => r.Root.Key).ToArray();
                    Assert.DoesNotContain(explanation.Slots, s => absent.Contains(s.Key));
                    Assert.DoesNotContain(explanation.Events, e => absent.Contains(e.Key));
                    Assert.Contains(explanation.Events, e => e.Key == next.Key);
                }
            }
        }
        else
        {
            Assert.Null(expected["Analysis"]); Assert.Null(expected["Compile"]);
            Assert.Empty(evaluation.CompletedRootIndices);
            Assert.All(evaluation.Results.Skip(1), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
            Assert.Equal(5, result.Resources.Count); Assert.Empty(result.Diagnostics); Assert.Empty(result.Warnings);
            Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedWeaponTails);
            if (id == "first-flight-later-final")
            {
                Assert.Equal("EVE_MISSILE_FLIGHT", result.Failure!.Code);
                Assert.Empty(result.CompletedMissileFlights); Assert.Null(result.Failure.ReloadContext);
                Assert.Equal(result.Plan.FlightPlan!.Pairs[0].RootOffset + 4, result.Reads.Count);
            }
            else
            {
                Assert.Equal("EVE_RELOAD_VOLUME", result.Failure!.Code);
                Assert.Single(result.CompletedMissileFlights);
                var context = Assert.IsType<EveOrdinaryWeaponReloadResult>(result.Failure.ReloadContext);
                Assert.False(context.Succeeded); Assert.Null(context.Projection);
                Assert.Same(result.CompletedWeaponChecks[0], context.Final);
                var stage = result.Plan.TailPlan!.Pairs[0];
                Assert.Equal(stage.RootOffset + 4, result.Reads.Count);
                for (var i = 0; i < 3; i++)
                    Assert.Same(result.Reads[stage.RootOffset + 1 + i], context.Reads[i]);
            }
            if (explanation is not null) Assert.Empty(explanation.Reads);
        }
        if (explanation is not null)
        {
            Assert.Same(graph.Query, explanation.Query);
            OrdinaryAssertions.Explanation(explanation);
            foreach (var action in explanation.Events.Where(e => e.ReplayEvent.RelatedSlot.HasValue))
                Assert.Equal(explanation.Slots.Single(s =>
                    s.ReplaySlot.Slot == action.ReplayEvent.RelatedSlot).Key, action.RelatedKey);
        }
        var originalReads = result.Reads.ToArray(); var originalTails = result.CompletedWeaponTails.ToArray();
        var originalSlots = explanation?.Slots.ToArray(); var originalEvents = explanation?.Events.ToArray();
        var another = service.EvaluateOrdinary(input, users);
        Assert.NotSame(instances.Plan, another.InstanceAdmission.Plan);
        Assert.NotSame(graph.Query, another.GraphAdmission!.Query);
        Assert.Equal(originalReads, result.Reads); Assert.Equal(originalTails, result.CompletedWeaponTails);
        if (explanation is not null)
        {
            Assert.Equal(originalSlots, explanation.Slots); Assert.Equal(originalEvents, explanation.Events);
            ServiceAssertions.Evaluation(evaluation, another.Evaluation!);
        }
        ExplanationAssertions.ReadOnly(result.CompletedWeaponTails);
    }
}
