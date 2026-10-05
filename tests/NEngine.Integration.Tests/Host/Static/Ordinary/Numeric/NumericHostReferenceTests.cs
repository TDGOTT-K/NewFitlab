using System.Text.Json.Nodes;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;

public sealed class NumericHostReferenceTests
{
    public static IEnumerable<object[]> Cases => CalibrationCases.All.SelectMany(c =>
        new[] { new object[] { c.Id, false }, new object[] { c.Id, true } });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Frozen_common_projection_preserves_bits_fields_order_and_publish_policy(string id, bool explain)
    {
        var control = CalibrationCases.All.Single(c => c.Id == id);
        var request = CalibrationCases.Request(control);
        using var fixture = new EffectFixture(CalibrationCases.Files(control, []), request);
        var expected = Expected(id);
        // Independently execute the unchanged public reference; keep its complete diagnostics.
        var observed = CalibrationCapture.Observe(fixture, request, out var full);
        Equal(expected, observed);
        Assert.NotNull(JsonNode.Parse(full));
        var service = new EveNativeStaticService(fixture.Data);
        StaticAttributeQuery[] users = [new("ship", 49), new("ship", 48)];
        var bytes = InstanceFixture.Bytes(request);
        var explained = explain ? service.ExplainOrdinaryInitialEvaluation(bytes, users) : null;
        var evaluated = explain ? null : service.EvaluateOrdinary(bytes, users);
        var state = explained?.State ?? evaluated!.State;
        var application = explained?.Application ?? evaluated!.Application!;
        var planning = explained?.QualificationPlanning ?? evaluated?.QualificationPlanning;
        if (id is "rig-offline" or "two-rig-offline" or "rifter-conflict" or "rifter-offline-conflict")
        {
            Assert.False(application.Succeeded); Assert.Null(application.Plan); Assert.Null(planning);
            Assert.Equal(EveNativeStaticState.ApplicationRejected, state);
            Assert.Null(explained?.GraphAdmission ?? evaluated?.GraphAdmission);
            Assert.Null(explained?.Qualification ?? evaluated?.Qualification);
            Assert.Null(explained?.Explanation); Assert.Null(evaluated?.Evaluation);
            Assert.False(application.InstallationValidation!.Succeeded);
            var issues = application.InstallationValidation.Diagnostics.Select(d =>
                new { d.Code, d.Message, d.InstanceId, d.Details });
            Equal(expected["Analysis"]!["Errors"], Serialize(issues));
            return;
        }
        Assert.Null(application.Error); Assert.NotNull(planning); Assert.Null(planning.Error);
        var plan = Assert.IsType<EveOrdinaryQualificationPlan>(planning.Plan);
        Assert.Same(application.InstallationValidation, plan.InstallationValidation);
        Assert.Same(application.InstallationValidation!.Slots, plan.Slots);
        var ordered = new List<string>();
        foreach (var slot in plan.Slots)
        {
            ordered.Add("ship/" + slot.CapacityAttributeId);
            if (slot.Slot != EveInstallationSlot.Rig) continue;
            ordered.Add("ship/" + plan.RigSize!.Record.Id);
            ordered.Add(slot.Origin.Module.Id + "/" + plan.RigSize.Record.Id);
        }
        var groups = Assert.IsType<EveOrdinaryGroupQualificationPlan>(plan.GroupPlan);
        ordered.AddRange(groups.Hardpoints.Select(h => "ship/" + h.AttributeId));
        foreach (var group in groups.Groups)
            foreach (var range in group.Ranges)
                ordered.AddRange(range.Members.Select(m => m.Module.Id + "/" + range.AttributeId));
        ordered.AddRange(["ship/49", "ship/48", "ship/15", "ship/11"]);
        ordered.AddRange(expected["RigReadOrder"]!.AsArray().Select(r => r!.GetValue<string>()));
        ordered.Add("ship/1132");
        ordered.AddRange(WeaponTailHostLayout.Tail(request, plan.InstancePlan).Select(t => t.Key));
        Assert.Equal(ordered.Count, plan.RootPlan.Roots.Count);
        Assert.Equal(ordered, plan.RootPlan.Roots.Select(r => r.ItemId + "/" + r.AttributeId));
        WeaponTailHostLayout.Plan(plan, explained?.ChargeValidation ?? evaluated!.ChargeValidation!, request);
        var query = (explained?.GraphAdmission ?? evaluated!.GraphAdmission)!.Query!;
        var result = explained?.Qualification ?? evaluated!.Qualification!;
        var explanation = explained?.Explanation;
        var evaluation = explanation?.Evaluation ?? evaluated!.Evaluation!;
        OrdinaryAssertions.Identity(query.InstancePlan == explained?.InstanceAdmission.Plan
            ? explained!.InstanceAdmission : evaluated!.InstanceAdmission, application, query);
        Assert.Same(plan, result.Plan); Assert.Same(plan.RootPlan, query.QualificationRootPlan);
        Assert.Equal(4, (int)result.Scope);
        Assert.Same(groups, result.Plan.GroupPlan);
        OrdinaryAssertions.Pending(fixture.Plan);
        if (expected["AnalyzeFailure"] is { } failure)
        {
            Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
            Assert.Empty(result.Resources); Assert.Empty(result.Warnings);
            Assert.NotNull(result.Failure);
            Equal(failure, Serialize(new { result.Failure.Code, result.Failure.Message, result.Failure.Details }));
        }
        else
        {
            Assert.True(result.IsComplete); Assert.Null(result.Failure);
            var analysis = expected["Analysis"]!;
            var errors = analysis["Errors"]!.AsArray().Where(e =>
                e!["Code"]!.GetValue<string>() is "SLOT_UNAVAILABLE" or "RIG_SIZE" or "HARDPOINT_LIMIT"
                    or "QUANTITY_LIMIT" or "ONLINE_GROUP_LIMIT" or "ACTIVE_GROUP_LIMIT");
            Equal(new JsonArray(errors.Select(e => e!.DeepClone()).ToArray()),
                Serialize(result.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details })));
            // Keep the complete frozen reference, including the unported drone resource rows.
            var resources = analysis["Resources"]!.AsArray().Where(r =>
                r!["Id"]!.GetValue<string>() is "cpu" or "powergrid" or "calibration"
                    or "launcherHardpoints" or "turretHardpoints");
            Equal(new JsonArray(resources.Select(r => r!.DeepClone()).ToArray()),
                Serialize(result.Resources.Select(r =>
                    new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
            Equal(analysis["Warnings"], Serialize(result.Warnings.Select(w =>
                new { w.Code, w.Message, w.InstanceId, w.Details })));
            Assert.Equal(result.Diagnostics.Count == 0, result.PermitsUserReads);
            WeaponTailHostLayout.Actual(result, JsonNode.Parse(full)!["Analysis"]);
            NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification.FinalWeaponAssertions
                .Sources(result, query, JsonNode.Parse(full)!["Analysis"], explanation);
        }
        Assert.Equal(result.PermitsUserReads ? EveNativeStaticState.Evaluated
            : EveNativeStaticState.QualificationRejected, state);
        Assert.Equal(evaluation.Qualification!.Reads, result.Reads);
        for (var i = 0; i < result.Reads.Count; i++)
        {
            Assert.Same(evaluation.Qualification.Reads[i], result.Reads[i]);
            Assert.Equal(plan.RootPlan.Roots[result.Reads[i].PlanOrdinal ?? i].Key, result.Reads[i].Key);
            Assert.Equal(i, result.Reads[i].ReadIndex);
        }
        Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (!result.PermitsUserReads)
        {
            Assert.Empty(evaluation.CompletedRootIndices);
            Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
            if (explanation is not null) Assert.Empty(explanation.Reads);
        }
        else Assert.Equal(new[] { 0, 1 }, evaluation.CompletedRootIndices);
        if (explanation is not null) OrdinaryAssertions.Explanation(explanation);
        WeaponTailHostOwnership.Check(application, planning, result, query, evaluation);
    }
}
