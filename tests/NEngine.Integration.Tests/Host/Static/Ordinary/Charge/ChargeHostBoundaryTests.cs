using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.ChargeHostReference;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Charge;

public sealed class ChargeHostBoundaryTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Unsupported_stops_before_application_and_retains_only_actual_prefix(bool later, bool explain)
    {
        var files = ChargeStructureFixture.Files(moduleGroup: later ? 20 : 512, defaults: [9000]);
        if (later) NativeFitting.WeaponSourceValidation.WeaponSourceFixture.Complete(files, 21, 31, false);
        files.Seal();
        var request = InstanceFixture.BasicRequest();
        if (later) request["items"]!.AsArray().Insert(0, new JsonObject
            { ["id"] = "first", ["typeId"] = 21, ["chargeTypeId"] = 31 });
        var service = new EveNativeStaticService(files.Admit());
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        var check = ChargeHostAssertions.Owned(host, service);
        Assert.Equal(EveNativeStaticState.ChargeRejected, host.State);
        Assert.Equal(EveOrdinaryChargeStatus.Unsupported, check.Status);
        Assert.Equal(EveOrdinaryChargeFailureKind.Capability, check.Failure!.Category);
        Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", check.Failure.Code);
        Assert.Equal("Loaded pair is outside ordinary charge capability.", check.Failure.Message);
        Assert.Equal(later ? EveOrdinaryChargeBarrier.DefaultEffect : EveOrdinaryChargeBarrier.Defender,
            check.Failure.Barrier);
        Assert.Null(check.Failure.Details); Assert.Null(check.Failure.Issues); Assert.Null(check.Failure.Attempt);
        Assert.Equal(later ? 1 : 0, check.CompletedPairs.Count);
        Assert.Equal(later ? new[] { 604, 51, 114, 116, 117, 118 } : Array.Empty<int>(),
            check.Attempts.Select(a => a.AttributeId));
        NativeFitting.WeaponSourceValidation.WeaponValidationAssertions.Owned(check,
            later ? [[604, 51, 114, 116, 117, 118]] : []);
        Assert.Equal(check.Attempts.Count, check.ValidatedInputs.Count);
        Assert.Equal(later ? 1 : 0, check.Failure.Pair.PairIndex);
        if (later)
        {
            Assert.Equal("module.first", check.CompletedPairs[0].Pair.Module.Id);
            Assert.Same(check.Attempts[0], check.ValidatedInputs[0]);
        }
        ChargeHostAssertions.Stopped(host);
    }

    [Theory]
    [InlineData("second-pair-cross", false)] [InlineData("second-pair-cross", true)]
    [InlineData("matched-604-bad-605", false)] [InlineData("matched-604-bad-605", true)]
    [InlineData("module-size-missing", false)] [InlineData("module-size-missing", true)]
    public void Pair_failure_preserves_completed_and_attempt_prefix_from_unmodified_reference(string id, bool explain)
    {
        var c = ChargeControls.Create(id); c.Files.Seal();
        var service = new EveNativeStaticService(c.Files.Admit());
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(c.Request), explain, null!);
        var check = ChargeHostAssertions.Owned(host, service);
        var frozen = ChargeAssertions.Read("ChargeValidation", "expected.json")[id]!["Actual"]!;
        ChargeAssertions.Failure(frozen["AnalyzeFailure"], check);
        WeaponSources.WeaponSourceHostAssertions.Sources(frozen["PairSources"]!, check,
            id == "second-pair-cross"
                ? [[604, 128, 128, 51, 64, 114, 116, 117, 118], [604]]
                : [[604, id == "matched-604-bad-605" ? 605 : 128]]);
        Assert.Equal(EveNativeStaticState.ChargeRejected, host.State); ChargeHostAssertions.Stopped(host);
        Assert.Equal(id == "second-pair-cross" ? 1 : 0, check.CompletedPairs.Count);
        Assert.Equal(id == "second-pair-cross" ? new[] { 604, 128, 128, 51, 64, 114, 116, 117, 118, 604 }
            : new[] { 604, id ==
            "matched-604-bad-605" ? 605 : 128 }, check.Attempts.Select(a => a.AttributeId));
        Assert.Equal(id == "second-pair-cross" ? 10 : 1, check.ValidatedInputs.Count);
        if (id == "second-pair-cross")
        {
            Assert.Equal(1, check.Failure!.Pair.PairIndex); Assert.Equal(1, check.Failure.Pair.ModuleIndex);
            Assert.Equal(4, check.Failure.Pair.ModuleInstanceIndex);
            Assert.Equal(5, check.Failure.Pair.ChargeInstanceIndex);
        }
        else Assert.Same(check.Attempts[^1], check.Failure!.Attempt);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void Successful_charge_survives_planning_or_graph_rejection(bool planningFailure, bool explain)
    {
        var c = ChargeCases.All[0]; var files = ChargeCases.Files(c, []);
        if (planningFailure) ChargeControls.Edit(files, [], "dogmaAttributes", 1547, row => row["name"] = "renamed");
        files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var request = ChargeCases.Request(c);
        if (planningFailure) request["items"]!.AsArray().Add(new JsonObject
            { ["id"] = "rigZ", ["typeId"] = 31680, ["slotIndex"] = 0, ["online"] = true });
        var host = ChargeHostAssertions.Run(service, InstanceFixture.Bytes(request), explain, null!);
        var check = ChargeHostAssertions.Owned(host, service);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, check.Status);
        Assert.Equal(3, check.CompletedPairs.Count); Assert.Equal(27, check.Attempts.Count);
        NativeFitting.WeaponSourceValidation.WeaponValidationAssertions.Owned(check,
            Enumerable.Repeat(NativeFitting.WeaponSourceValidation.WeaponValidationAssertions.Turret, 3).ToArray());
        Assert.True(host.Application!.Succeeded);
        Assert.Null(host.Qualification); Assert.Null(host.Evaluation); Assert.Null(host.Explanation);
        if (planningFailure)
        {
            Assert.Equal(EveNativeStaticState.QualificationRejected, host.State);
            Assert.Equal(EveOrdinaryQualificationPlanningFailure.RigSizeDefinition, host.Planning!.Error!.Category);
            Assert.Null(host.Graph); Assert.Null(host.Planning.Plan);
        }
        else
        {
            Assert.Equal(EveNativeStaticState.GraphRejected, host.State); Assert.True(host.Planning!.Succeeded);
            Assert.Equal(EveNativeGraphFailure.Queries, host.Graph!.Error!.Category); Assert.Null(host.Graph.Query);
        }
    }

    [Fact]
    public void Interleaving_and_input_mutation_preserve_closed_charge_and_direct_explanation_ownership()
    {
        var files = HostCases.Files(new("offline-legal"), []);
        var service = new EveNativeStaticService(files.Admit());
        var request = HostCases.Request(new("offline-legal"));
        var bytes = InstanceFixture.Bytes(request);
        var roots = new List<StaticAttributeQuery> { new("ship", 49), new("ship", 48) };
        var first = service.ExplainOrdinaryInitialEvaluation(bytes, roots);
        Assert.Equal(EveNativeStaticState.Evaluated, first.State);
        var charge = first.ChargeValidation!;
        var saved = ChargeAssertions.Json(new { charge.CompletedPairs, charge.Attempts, charge.ValidatedInputs });
        var original = roots.ToArray(); roots.Clear(); Array.Fill(bytes, (byte)0);
        var bad = HostCases.Request(new("occupied-bad"));
        var rejected = service.EvaluateOrdinary(InstanceFixture.Bytes(bad), null!);
        Assert.Equal(EveNativeStaticState.ChargeRejected, rejected.State);
        var repeated = service.EvaluateOrdinary(InstanceFixture.Bytes(request), original);
        Assert.Equal(EveNativeStaticState.Evaluated, repeated.State);
        Assert.NotSame(charge, repeated.ChargeValidation); Assert.NotSame(charge.Plan, repeated.ChargeValidation!.Plan);
        Assert.NotSame(charge.Attempts, repeated.ChargeValidation.Attempts);
        ChargeAssertions.Equal(saved, ChargeAssertions.Json(new
            { charge.CompletedPairs, charge.Attempts, charge.ValidatedInputs }));
        Assert.Same(first.InstanceAdmission.Plan, charge.Plan); Assert.Same(service.Data, charge.Plan.Data);
        ServiceAssertions.Evaluation(first.Explanation!.Evaluation, repeated.Evaluation!);
        OrdinaryAssertions.Explanation(first.Explanation);
        foreach (var slot in first.Explanation.Slots)
        {
            Assert.Single(first.Explanation.Events, e => e.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(first.Explanation.Events, e => e.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotEnd);
        }
        Assert.Equal(new[] { 0, 1 }, first.Explanation.Reads.Select(r => r.RequestIndex));
    }

    [Fact]
    public void Explicit_entries_keep_null_charge_even_when_ordinary_pair_is_rejected()
    {
        var files = ChargeCases.Files(new("rifter-cross", Cross: true), []); files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var bytes = InstanceFixture.Bytes(ChargeCases.Request(new("rifter-cross", Cross: true)));
        var ordinary = service.EvaluateOrdinary(bytes, null!);
        Assert.Equal(EveNativeStaticState.ChargeRejected, ordinary.State);
        var value = service.Evaluate(bytes, [], [new("ship", 49)]);
        var replay = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, [], [new("ship", 49)]);
        Assert.Equal(EveNativeStaticState.Evaluated, value.State); Assert.Equal(value.State, replay.State);
        Assert.Null(value.ChargeValidation); Assert.Null(replay.ChargeValidation);
        Assert.Null(value.Application); Assert.Null(replay.Application);
        Assert.Null(value.QualificationPlanning); Assert.Null(replay.QualificationPlanning);
        Assert.Null(value.Qualification); Assert.Null(replay.Qualification);
        ServiceAssertions.Evaluation(value.Evaluation!, replay.Explanation!.Evaluation);
    }
}
