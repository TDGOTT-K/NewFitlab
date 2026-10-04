using System.Reflection;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;

public sealed class NumericHostBoundaryTests
{
    [Fact]
    public void Missing_qualification_metadata_rejects_before_invalid_queries_without_partial_results()
    {
        var files = ApplicationFixture.Files(); files.Seal();
        var service = new EveNativeStaticService(files.Admit());
        var request = ApplicationFixture.Request();
        request["skills"] = new System.Text.Json.Nodes.JsonObject
        { ["3319"] = 1, ["3320"] = 1, ["3321"] = 1 };
        request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var bytes = InstanceFixture.Bytes(request);
        var result = service.EvaluateOrdinary(bytes, null!);
        var replay = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        Assert.Equal(EveNativeStaticState.QualificationRejected, result.State);
        Assert.Equal(result.State, replay.State);
        Assert.True(result.Application!.Succeeded); Assert.True(replay.Application!.Succeeded);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.Roots, result.QualificationPlanning!.Error!.Category);
        Assert.Equal(result.QualificationPlanning.Error, replay.QualificationPlanning!.Error);
        Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation); Assert.Null(result.Qualification);
        Assert.Null(replay.GraphAdmission); Assert.Null(replay.Explanation); Assert.Null(replay.Qualification);
        Assert.Null(result.QualificationPlanning.Plan); Assert.Null(replay.QualificationPlanning.Plan);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Missing_or_ambiguous_size_definition_rejects_in_planning(bool duplicate)
    {
        var c = new CalibrationCase("rigSize-definition", Rigs: [31680]);
        var files = CalibrationCases.Files(c, []);
        Change(files, "dogmaAttributes", duplicate ? 1153 : 1547,
            row => row["name"] = duplicate ? "rigSize" : "renamedSize");
        using var f = new EffectFixture(files, CalibrationCases.Request(c));
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(CalibrationCases.Request(c));
        var result = service.EvaluateOrdinary(bytes, null!);
        var replay = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        Assert.Equal(EveNativeStaticState.QualificationRejected, result.State);
        Assert.Equal(result.State, replay.State);
        Assert.True(result.Application!.Succeeded); Assert.True(replay.Application!.Succeeded);
        Assert.Equal(EveOrdinaryQualificationPlanningFailure.RigSizeDefinition,
            result.QualificationPlanning!.Error!.Category);
        Assert.Equal(result.QualificationPlanning.Error, replay.QualificationPlanning!.Error);
        Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation); Assert.Null(result.Qualification);
        Assert.Null(replay.GraphAdmission); Assert.Null(replay.Explanation); Assert.Null(replay.Qualification);
    }

    [Fact]
    public void Original_constructor_signatures_and_explicit_entry_keep_null_qualification()
    {
        var c = CalibrationCases.All[0];
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(CalibrationCases.Request(c));
        var ordinary = service.EvaluateOrdinary(bytes, [new("ship", 49)]);
        var replay = service.ExplainOrdinaryInitialEvaluation(bytes, [new("ship", 49)]);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, Enum.GetValues<EveNativeStaticState>().Select(v => (int)v));
        Assert.Equal(4, (int)EveNativeStaticState.QualificationRejected);
        Assert.Equal(5, (int)EveNativeStaticState.ChargeRejected);
        foreach (var type in new[] { typeof(EveNativeStaticResult), typeof(EveNativeStaticExplanationResult) })
        {
            var constructors = type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.Equal(new[] { 3, 4, 6, 7 }, constructors.Select(v => v.GetParameters().Length).Order());
            Assert.All(constructors.SelectMany(v => v.GetParameters()), p => Assert.False(p.IsOptional));
            foreach (var count in new[] { 3, 4, 6, 7 })
            {
                var isReplay = type == typeof(EveNativeStaticExplanationResult);
                object? payload = isReplay ? replay.Explanation : ordinary.Evaluation;
                object?[] args = [ordinary.InstanceAdmission, ordinary.GraphAdmission, payload,
                    ordinary.Application, ordinary.QualificationPlanning, ordinary.Qualification,
                    ordinary.ChargeValidation];
                var instance = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic,
                    null, args.Take(count).ToArray(), null)!;
                Assert.Same(ordinary.InstanceAdmission, type.GetProperty("InstanceAdmission")!.GetValue(instance));
                Assert.Same(ordinary.GraphAdmission, type.GetProperty("GraphAdmission")!.GetValue(instance));
                Assert.Same(payload, type.GetProperty(isReplay ? "Explanation" : "Evaluation")!.GetValue(instance));
                Assert.Same(count >= 4 ? ordinary.Application : null,
                    type.GetProperty("Application")!.GetValue(instance));
                Assert.Same(count >= 6 ? ordinary.QualificationPlanning : null,
                    type.GetProperty("QualificationPlanning")!.GetValue(instance));
                Assert.Same(count >= 6 ? ordinary.Qualification : null,
                    type.GetProperty("Qualification")!.GetValue(instance));
                Assert.Same(count == 7 ? ordinary.ChargeValidation : null,
                    type.GetProperty("ChargeValidation")!.GetValue(instance));
            }
        }
        var explicitValue = service.Evaluate(bytes, [], [new("ship", 49)]);
        var explicitReplay = EveNativeStaticExplanation.ExplainInitialEvaluation(service, bytes, [], [new("ship", 49)]);
        Assert.Null(explicitValue.QualificationPlanning); Assert.Null(explicitValue.Qualification);
        Assert.Null(explicitReplay.QualificationPlanning); Assert.Null(explicitReplay.Qualification);
        Assert.Null(explicitValue.ChargeValidation); Assert.Null(explicitReplay.ChargeValidation);
        Assert.Null(explicitValue.Application); Assert.Null(explicitReplay.Application);
        Assert.Null(explicitValue.Evaluation!.Qualification);
        Assert.Null(explicitReplay.Explanation!.Evaluation.Qualification);
    }

    [Fact]
    public void Overlapping_roots_share_replay_slots_and_interleaved_requests_keep_original_ownership()
    {
        var c = CalibrationCases.All[0];
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var service = new EveNativeStaticService(f.Data);
        var bytes = InstanceFixture.Bytes(CalibrationCases.Request(c));
        var users = new List<StaticAttributeQuery> { new("ship", 49), new("ship", 48), new("ship", 14) };
        var first = service.ExplainOrdinaryInitialEvaluation(bytes, users);
        Assert.Equal(EveNativeStaticState.Evaluated, first.State);
        var original = users.ToArray(); users.Clear(); Array.Fill(bytes, (byte)0);
        var repeated = service.EvaluateOrdinary(InstanceFixture.Bytes(CalibrationCases.Request(c)), original);
        var rejectedRequest = CalibrationCases.Request(new("bad-size", Rigs: [34268]));
        var rejected = service.EvaluateOrdinary(InstanceFixture.Bytes(rejectedRequest), original);
        Assert.Equal(EveNativeStaticState.QualificationRejected, rejected.State);
        Assert.NotSame(first.Qualification, repeated.Qualification);
        Assert.NotSame(first.QualificationPlanning, repeated.QualificationPlanning);
        ServiceAssertions.Evaluation(first.Explanation!.Evaluation, repeated.Evaluation!);
        var result = first.Qualification!;
        NumericHostAssertions.Ownership(first.Application!, first.QualificationPlanning!, result,
            first.GraphAdmission!.Query!, first.Explanation.Evaluation);
        foreach (var read in first.Explanation.Reads)
        {
            var qualified = result.Reads.First(r => r.Key == read.Key);
            Assert.Equal(qualified.Slot, read.Slot); Assert.Equal(qualified.ValueBits, read.Result.ValueBits);
            Assert.Same(qualified.Source.Item, read.Result.Item);
        }
        foreach (var slot in first.Explanation.Slots)
        {
            Assert.Single(first.Explanation.Events, e => e.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotStart);
            Assert.Single(first.Explanation.Events, e => e.ReplayEvent.Slot == slot.ReplaySlot.Slot
                && e.ReplayEvent.Kind == AttributeReplayKind.SlotEnd);
        }
    }
}
