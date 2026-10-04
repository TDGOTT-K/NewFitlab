using System.Collections;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Core.Fitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Installation;

internal static class InstallationHostAssertions
{
    internal static EveOrdinaryEffectResult[] Compare(EffectFixture fixture, JsonObject request,
        bool rejected, params string[] otherErrors)
    {
        var expected = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        Assert.True(expected.StaticCoverageComplete); Assert.Empty(expected.Warnings);
        var installation = expected.Errors.Where(e => e.Code is
            "SLOT_UNSUPPORTED" or "SLOT_OCCUPIED" or "RIG_OFFLINE").ToArray();
        var states = expected.Errors.Where(e => e.Code.StartsWith("MODULE_", StringComparison.Ordinal)).ToArray();
        Assert.Equal(otherErrors, expected.Errors.Except(installation).Except(states).Select(e => e.Code));
        var service = new EveNativeStaticService(fixture.Data);
        var bytes = InstanceFixture.Bytes(request);
        // Explanation is invoked first and must produce its own evaluation on success.
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, [new("ship", 37)]);
        var actual = service.EvaluateOrdinary(bytes, [new("ship", 37)]);
        var sizeRejected = !rejected && otherErrors.Contains("RIG_SIZE");
        Assert.Equal(rejected ? EveNativeStaticState.ApplicationRejected
            : sizeRejected ? EveNativeStaticState.QualificationRejected : EveNativeStaticState.Evaluated,
            explained.State);
        Assert.Equal(explained.State, actual.State);
        if (rejected)
        {
            Assert.Null(explained.GraphAdmission); Assert.Null(explained.Explanation);
            Assert.Null(actual.GraphAdmission); Assert.Null(actual.Evaluation);
        }
        else if (sizeRejected)
        {
            foreach (var result in new[] { explained.Qualification!, actual.Qualification! })
            {
                Assert.True(result.IsComplete); Assert.False(result.PermitsUserReads);
                var issue = Assert.Single(result.Diagnostics);
                var frozen = Assert.Single(expected.Errors, e => e.Code == "RIG_SIZE");
                NativeFitting.OrdinaryQualification.QualificationFixture.Equal(
                    NativeFitting.OrdinaryQualification.QualificationFixture.Serialize(
                        new { frozen.Code, frozen.Message, frozen.InstanceId, frozen.Details }),
                    NativeFitting.OrdinaryQualification.QualificationFixture.Serialize(
                        new { issue.Code, issue.Message, issue.InstanceId, issue.Details }));
                Assert.Same(result.Plan.Slots.Single(s => s.Slot == EveInstallationSlot.Rig), issue.Origin);
                Assert.All(issue.Sources, r => Assert.Same(result.Reads[r.ReadIndex], r));
            }
            Assert.Empty(actual.Evaluation!.CompletedRootIndices);
            Assert.All(actual.Evaluation.Results, r => Assert.Equal(
                NEngine.Admission.Static.StaticQueryStatus.NotEvaluated, r.Status));
            Assert.Empty(explained.Explanation!.Reads);
            ServiceAssertions.Evaluation(actual.Evaluation, explained.Explanation.Evaluation);
        }
        else
        {
            Assert.NotNull(explained.Explanation); Assert.NotNull(actual.Evaluation);
            ServiceAssertions.Evaluation(actual.Evaluation, explained.Explanation.Evaluation);
            OrdinaryAssertions.Explanation(explained.Explanation);
        }
        var applications = new[] { explained.Application!, actual.Application! };
        Assert.NotSame(applications[0], applications[1]);
        Assert.NotSame(applications[0].InstallationValidation, applications[1].InstallationValidation);
        foreach (var (plan, application) in new[]
            { (explained.InstanceAdmission.Plan!, applications[0]), (actual.InstanceAdmission.Plan!, applications[1]) })
        {
            var check = Assert.IsType<EveInstallationValidationResult>(application.InstallationValidation);
            Assert.Same(plan, check.Instances);
            Assert.Equal(installation.Length == 0, check.Succeeded);
            Issues(installation, check.Diagnostics); Origins(check);
            StateAssertions.Issues(states, application.StateDiagnostics);
            StateAssertions.Origins(plan, application.StateDiagnostics);
            OrdinaryAssertions.Coverage(plan, application); OrdinaryAssertions.Pending(plan);
            if (rejected)
            {
                Assert.False(application.Succeeded); Assert.Null(application.Plan);
                Assert.NotNull(application.Error); Assert.Null(application.Error.CoverageIndex);
                if (states.Length > 0) Assert.Equal(EveOrdinaryEffectFailure.State, application.Error.Category);
                else
                {
                    Assert.Equal(EveOrdinaryEffectFailure.Installation, application.Error.Category);
                    Assert.Equal(check.Diagnostics[0].Code, application.Error.Code);
                    Assert.Equal($"instances[{check.Diagnostics[0].Origin.InstanceIndex}]/installation",
                        application.Error.Path);
                }
            }
            else Assert.Same(plan, application.Plan!.InstancePlan);
        }
        return applications;
    }

    internal static void Issues(IReadOnlyList<FitIssue> expected,
        IReadOnlyList<EveInstallationDiagnostic> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var e = expected[i]; var a = actual[i];
            Assert.Equal(e.Code, a.Code); Assert.Equal(e.Message, a.Message);
            Assert.Equal(e.InstanceId, a.InstanceId);
            Assert.Equal(e.Code switch
            {
                "SLOT_UNSUPPORTED" => EveInstallationDiagnosticKind.SlotUnsupported,
                "SLOT_OCCUPIED" => EveInstallationDiagnosticKind.SlotOccupied,
                _ => EveInstallationDiagnosticKind.RigOffline,
            }, a.Kind);
            if (e.Details is null) Assert.Null(a.Details);
            else
            {
                Assert.NotNull(a.Details);
                Assert.Equal(e.Details.FieldPath, a.Details.FieldPath);
                Assert.Equal(e.Details.TypeId, a.Details.TypeId);
                Assert.Equal(e.Details.InstanceId, a.Details.InstanceId);
                Assert.Equal(e.Details.ResourceId, a.Details.ResourceId);
                Assert.Equal(e.Details.Used, a.Details.Used); Assert.Equal(e.Details.Limit, a.Details.Limit);
                Assert.Equal(e.Details.SkillTypeId, a.Details.SkillTypeId);
                Assert.Null(e.Details.Dependencies); Assert.Null(a.Details.Dependencies);
            }
        }
    }

    internal static void Origins(EveInstallationValidationResult check)
    {
        var plan = check.Instances;
        foreach (var origin in check.Slots.Select(s => s.Origin).Concat(check.Diagnostics.Select(d => d.Origin)))
        {
            Assert.Same(plan.Instances[origin.InstanceIndex], origin.Module);
            Assert.Same(plan.Instances.Where(i => i.CategoryId == 7).ElementAt(origin.ModuleIndex), origin.Module);
            Assert.Same(plan.DeclaredStates.Single(s => s.InstanceId == origin.Module.Id), origin.DeclaredState);
            Assert.Equal("module." + origin.InstanceId, origin.Module.Id);
            Assert.Same(origin.Module.TypeSource, origin.TypeSource);
            Assert.Same(plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == origin.Module.TypeId),
                origin.TypeDogma);
            Assert.Same(origin.TypeDogma?.Record, origin.DogmaSource);
        }
        foreach (var slot in check.Slots)
        {
            Assert.Same(slot.Origin.TypeDogma!.Effects.Single(e => e.EffectId == slot.MarkerReference.EffectId),
                slot.MarkerReference);
            Assert.Same(plan.Data.Effects.Single(e => e.Record.Id == slot.MarkerReference.EffectId), slot.MarkerSource);
            Assert.Equal(slot.Origin.DeclaredState.SlotIndex, slot.SlotIndex);
            Assert.Equal(slot.MarkerReference.EffectId switch
            {
                12 => (EveInstallationSlot.High, 14), 13 => (EveInstallationSlot.Mid, 13),
                11 => (EveInstallationSlot.Low, 12), _ => (EveInstallationSlot.Rig, 1137),
            }, (slot.Slot, slot.CapacityAttributeId));
        }
        foreach (var value in new object[] { check.Slots, check.Diagnostics })
        {
            var list = Assert.IsAssignableFrom<IList>(value);
            Assert.True(list.IsReadOnly); Assert.Throws<NotSupportedException>(() => list.Clear());
        }
    }
}
