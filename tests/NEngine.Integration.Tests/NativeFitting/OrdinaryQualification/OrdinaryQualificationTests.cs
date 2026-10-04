using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.OrdinaryQualification;

public sealed class OrdinaryQualificationTests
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
        var application = EveOrdinaryEffectApplication.CompileWithInstallation(fixture.Plan, fixture.Data);
        var planning = EveOrdinaryQualificationPlanning.Create(application);
        if (id is "rig-offline" or "two-rig-offline" or "rifter-conflict" or "rifter-offline-conflict")
        {
            Assert.False(application.Succeeded); Assert.Null(application.Plan); Assert.Null(planning.Plan);
            Assert.Equal(EveOrdinaryQualificationPlanningFailure.ApplicationRejected, planning.Error!.Category);
            Assert.False(application.InstallationValidation!.Succeeded);
            var issues = application.InstallationValidation.Diagnostics.Select(d =>
                new { d.Code, d.Message, d.InstanceId, d.Details });
            Equal(expected["Analysis"]!["Errors"], Serialize(issues));
            return;
        }
        Assert.Null(application.Error); Assert.Null(planning.Error);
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
        ordered.AddRange(["ship/49", "ship/48", "ship/15", "ship/11"]);
        ordered.AddRange(expected["RigReadOrder"]!.AsArray().Select(r => r!.GetValue<string>()));
        ordered.Add("ship/1132");
        Assert.Equal(ordered, plan.RootPlan.Roots.Select(r => r.ItemId + "/" + r.AttributeId));
        var query = Query(plan);
        var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        Assert.Empty(session.Reads);
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Same(plan, result.Plan); Assert.Same(plan.RootPlan, query.QualificationRootPlan);
        Assert.Equal(EveOrdinaryQualificationScope.SlotCapacityRigSizeCpuPowergridCalibration, result.Scope);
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
                e!["Code"]!.GetValue<string>() is "SLOT_UNAVAILABLE" or "RIG_SIZE");
            Equal(new JsonArray(errors.Select(e => e!.DeepClone()).ToArray()),
                Serialize(result.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details })));
            // hardpoint/group and the other resource rows are outside this expressly limited projection.
            var resources = analysis["Resources"]!.AsArray().Where(r =>
                r!["Id"]!.GetValue<string>() is "cpu" or "powergrid" or "calibration");
            Equal(new JsonArray(resources.Select(r => r!.DeepClone()).ToArray()),
                Serialize(result.Resources.Select(r =>
                    new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
            Equal(analysis["Warnings"], Serialize(result.Warnings.Select(w =>
                new { w.Code, w.Message, w.InstanceId, w.Details })));
            Assert.Equal(result.Diagnostics.Count == 0, result.PermitsUserReads);
            Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
        }
        Assert.Equal(session.Reads, result.Reads);
        for (var i = 0; i < result.Reads.Count; i++)
        {
            Assert.Same(session.Reads[i], result.Reads[i]);
            Assert.Equal(plan.RootPlan.Roots[i].Key, result.Reads[i].Key);
            Assert.Equal(i, result.Reads[i].ReadIndex);
        }
        var explanation = explain ? session.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = explanation?.Evaluation ?? session.CompleteUserEvaluation(result.PermitsUserReads);
        Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (!result.PermitsUserReads)
        {
            Assert.Empty(evaluation.CompletedRootIndices);
            Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
            if (explanation is not null) Assert.Empty(explanation.Reads);
        }
        else Assert.Equal(new[] { 0, 1 }, evaluation.CompletedRootIndices);
        Assert.True(session.IsCompleted);
    }
}
