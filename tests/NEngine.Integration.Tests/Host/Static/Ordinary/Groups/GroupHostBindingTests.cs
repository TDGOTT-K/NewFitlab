using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.GroupQualification;
using NEngine.Integration.Tests.NativeFitting.GroupReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Groups;

public sealed class GroupHostBindingTests
{
    [Fact]
    public void Direct_explanation_shares_group_slots_and_interleaved_requests_keep_original_objects()
    {
        var c = GroupCases.All[0]; var request = GroupCases.Request(c);
        using var f = new EffectFixture(GroupCases.Files(c, []), request);
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(request);
        var users = new List<StaticAttributeQuery>
            { new("bad", 49), new("ship", 101), new("module.gun1", 1544, true), new("ship", 14) };
        var first = service.ExplainOrdinaryInitialEvaluation(bytes, users);
        Assert.Equal(EveNativeStaticState.Evaluated, first.State);
        var original = users.ToArray(); users.Clear(); Array.Fill(bytes, (byte)0);
        var repeated = service.EvaluateOrdinary(InstanceFixture.Bytes(request), original);
        var rejectedRequest = request.DeepClone().AsObject();
        rejectedRequest["items"]![0]!["slotIndex"] = 31;
        var rejected = service.ExplainOrdinaryInitialEvaluation(InstanceFixture.Bytes(rejectedRequest), original);
        Assert.Equal(EveNativeStaticState.QualificationRejected, rejected.State);
        Assert.Empty(rejected.Explanation!.Reads);
        Assert.NotSame(first.InstanceAdmission.Plan, repeated.InstanceAdmission.Plan);
        Assert.NotSame(first.GraphAdmission!.Query, repeated.GraphAdmission!.Query);
        Assert.NotSame(first.QualificationPlanning, repeated.QualificationPlanning);
        Assert.NotSame(first.Qualification!.Plan.GroupPlan, repeated.Qualification!.Plan.GroupPlan);
        var explanation = first.Explanation!; var result = first.Qualification;
        ServiceAssertions.Evaluation(explanation.Evaluation, repeated.Evaluation!);
        ServiceAssertions.Evaluation(repeated.Evaluation!,
            service.EvaluateOrdinary(InstanceFixture.Bytes(request), original).Evaluation!);
        NumericHostAssertions.Ownership(first.Application!, first.QualificationPlanning!, result,
            first.GraphAdmission.Query!, explanation.Evaluation);
        NumericHostAssertions.Ownership(repeated.Application!, repeated.QualificationPlanning!,
            repeated.Qualification, repeated.GraphAdmission.Query!, repeated.Evaluation!);
        Assert.Same(first.GraphAdmission.Query, explanation.Query);
        Assert.Equal(new[] { 1, 2, 3 }, explanation.Evaluation.CompletedRootIndices);
        Assert.Equal(new[] { 1, 2, 3 }, explanation.Reads.Select(r => r.RequestIndex));
        Assert.Equal(new[] { 0, 1, 2 }, explanation.Reads.Select(r => r.RootOrdinal));
        Assert.Equal(StaticQueryStatus.UnknownItem, explanation.Evaluation.Results[0].Status);
        var duplicates = result.Reads.Where(r => r.Key.Item == "ship" && r.Key.Attribute == 14).ToArray();
        Assert.Equal(3, duplicates.Length); Assert.Single(duplicates.Select(r => r.Slot).Distinct());
        foreach (var read in explanation.Reads)
        {
            var qualified = result.Reads.First(r => r.Key == read.Key);
            Assert.Equal(qualified.Slot, read.Slot); Assert.Equal(qualified.ValueBits, read.Result.ValueBits);
            Assert.Same(qualified.Source.Item, read.Result.Item);
            Assert.Same(qualified.Source.Definition, read.Result.Definition);
        }
        foreach (var read in result.Reads)
        {
            var slot = explanation.Slots.Single(s => s.Key == read.Key);
            Assert.Same(slot.Item, read.Source.Item); Assert.Same(slot.Definition, read.Source.Definition);
            Assert.Same(slot.ExplicitValue, read.Source.ExplicitValue);
            Assert.Same(slot.BaseSource, read.Source.BaseSource);
        }
        foreach (var slot in explanation.Slots)
        {
            Assert.Single(explanation.Events, e => e.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(explanation.Events, e => e.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotEnd);
        }
        OrdinaryAssertions.Explanation(explanation);
    }

    [Fact]
    public void Group_rejection_keeps_all_resources_and_warnings_from_public_reference()
    {
        var c = new GroupCase("host-warning", Quantity: 2, Online: 2, ActiveLimit: 1, ActiveCount: 3,
            Hardpoints: 2, BothMarkers: true);
        var files = GroupCases.Files(c, []);
        Value(files, 587, 48, 1); Value(files, 587, 11, 1);
        var request = GroupCases.Request(c);
        using var f = new EffectFixture(files, request);
        // Observe the unchanged public entry before either Host mode; persist the complete local reference.
        var expected = GroupCapture.Observe(f, request, out var full);
        var output = Path.Combine(StaticDataFixture.Root, ".tools/T144-local-reference", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "input.json"), request.ToJsonString());
        File.WriteAllBytes(Path.Combine(output, "manifest.json"), files.ManifestBytes);
        File.WriteAllText(Path.Combine(output, "full-analysis.json"), full);
        File.WriteAllText(Path.Combine(output, "actual.json"), expected.ToJsonString());
        GroupLocalEvidence.Write(f, output);
        var service = new EveNativeStaticService(f.Data); var bytes = InstanceFixture.Bytes(request);
        StaticAttributeQuery[] users = [new("bad", 49), new("ship", 101), new("ship", 49)];
        var replay = service.ExplainOrdinaryInitialEvaluation(bytes, users);
        var value = service.EvaluateOrdinary(bytes, users);
        foreach (var result in new[] { replay.Qualification!, value.Qualification! })
        {
            WeaponTailHostOutcome.Group(expected, result, JsonNode.Parse(full)!["Analysis"]!);
            GroupHostAssertions.Plan(result.Plan, expected["Sources"]!,
                WeaponTailHostLayout.Tail(request, result.Plan.InstancePlan).Select(t => t.Key)
                    .Concat(["pilot/352", "ship/283", "ship/1271", "pilot/458", "ship/283", "ship/1271"]).ToArray());
            WeaponTailHostLayout.Plan(result.Plan, ReferenceEquals(result, replay.Qualification)
                ? replay.ChargeValidation! : value.ChargeValidation!, request);
            var query = ReferenceEquals(result, replay.Qualification)
                ? replay.GraphAdmission!.Query! : value.GraphAdmission!.Query!;
            NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification.FinalWeaponAssertions
                .Sources(result, query, JsonNode.Parse(full)!["Analysis"]);
            Assert.Equal(6, result.Diagnostics.Count); Assert.Equal(2, result.Warnings.Count);
            Assert.Equal(8, result.Resources.Count); Assert.False(result.PermitsUserReads);
            WeaponTailHostLayout.Actual(result, JsonNode.Parse(full)!["Analysis"]);
            foreach (var warning in result.Warnings)
            {
                Assert.Null(warning.Origin);
                foreach (var source in warning.Sources) Assert.Same(result.Reads[source.ReadIndex], source);
            }
        }
        Assert.Equal(EveNativeStaticState.QualificationRejected, replay.State);
        Assert.Equal(replay.State, value.State);
        ServiceAssertions.Evaluation(value.Evaluation!, replay.Explanation!.Evaluation);
        WeaponTailHostOwnership.Check(replay.Application!, replay.QualificationPlanning!, replay.Qualification!,
            replay.GraphAdmission!.Query!, replay.Explanation.Evaluation);
        WeaponTailHostOwnership.Check(value.Application!, value.QualificationPlanning!, value.Qualification!,
            value.GraphAdmission!.Query!, value.Evaluation!);
        Assert.Equal(StaticQueryStatus.UnknownItem, value.Evaluation!.Results[0].Status);
        Assert.All(value.Evaluation.Results.Skip(1), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        Assert.Empty(value.Evaluation.CompletedRootIndices); Assert.Equal(-1, value.Evaluation.FirstFaultIndex);
        Assert.Empty(replay.Explanation.Reads);
    }
}
