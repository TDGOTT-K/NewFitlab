using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;

public sealed class NumericHostRuleTests
{
    [Theory]
    [InlineData(2.0)] [InlineData(2.5)] [InlineData(3.0)] [InlineData(-1.0)]
    public void Slot_capacity_keeps_final_double_semantics(double capacity)
    {
        var c = CalibrationCases.All[0]; var files = CalibrationCases.Files(c, []);
        Value(files, 587, 14, capacity);
        Change(files, "dogmaAttributes", 14, row => row["unitID"] = 106);
        var request = CalibrationCases.Request(c);
        using var f = new EffectFixture(files, request);
        Compare(f, request);
    }

    [Fact]
    public void Multiple_slot_and_size_errors_still_read_all_resources_and_warnings()
    {
        var c = new CalibrationCase("multi-error", Rigs: [34268, 34268], Capacity: 1, Cpu: 200, Pg: 200);
        var files = CalibrationCases.Files(c, []);
        Value(files, 587, 14, 0); Value(files, 587, 1137, 0);
        var request = CalibrationCases.Request(c);
        using var f = new EffectFixture(files, request);
        var result = Compare(f, request);
        Assert.True(result.Diagnostics.Count >= 7); Assert.Equal(3, result.Warnings.Count);
        Assert.Equal(result.Plan.RootPlan.Roots.Count, result.Reads.Count);
        Assert.False(result.PermitsUserReads); Assert.True(result.IsComplete);
    }

    [Theory]
    [InlineData(49, 48, 0.0)] [InlineData(49, 48, 1.0)]
    [InlineData(15, 11, 0.0)] [InlineData(15, 11, 1.0)]
    public void Resource_exact_boundary_and_excess_use_frozen_final_values(int load, int capacity, double excess)
    {
        var c = CalibrationCases.All[0]; var request = CalibrationCases.Request(c);
        double used;
        using (var baseline = new EffectFixture(CalibrationCases.Files(c, []), request))
        {
            var service = new EveNativeStaticService(baseline.Data);
            var result = service.EvaluateOrdinary(InstanceFixture.Bytes(request), [new("ship", load)]);
            used = Assert.IsType<double>(result.Evaluation!.Results[0].Value);
        }
        var files = CalibrationCases.Files(c, []);
        Value(files, 587, capacity, used - excess);
        using var f = new EffectFixture(files, request);
        var actual = Compare(f, request);
        var resource = actual.Resources.Single(r => r.Id == (load == 49 ? "cpu" : "powergrid"));
        Assert.Equal(excess == 0, resource.WithinCapacity);
        Assert.True(actual.PermitsUserReads);
        Assert.Equal(excess == 0 ? 0 : 1, actual.Warnings.Count);
    }

    private static EveOrdinaryQualificationResult Compare(EffectFixture f, JsonObject request)
    {
        var expected = CalibrationCapture.Observe(f, request, out var full);
        Assert.NotNull(JsonNode.Parse(full)); Assert.Null(expected["AnalyzeFailure"]);
        var service = new EveNativeStaticService(f.Data); var bytes = InstanceFixture.Bytes(request);
        var replay = service.ExplainOrdinaryInitialEvaluation(bytes, [new("ship", 49)]);
        var value = service.EvaluateOrdinary(bytes, [new("ship", 49)]);
        foreach (var result in new[] { replay.Qualification!, value.Qualification! })
        {
            Assert.True(result.IsComplete); Assert.Null(result.Failure);
            var errors = expected["Analysis"]!["Errors"]!.AsArray().Where(e =>
                e!["Code"]!.GetValue<string>() is "SLOT_UNAVAILABLE" or "RIG_SIZE" or "HARDPOINT_LIMIT"
                    or "QUANTITY_LIMIT" or "ONLINE_GROUP_LIMIT" or "ACTIVE_GROUP_LIMIT");
            Equal(new JsonArray(errors.Select(e => e!.DeepClone()).ToArray()),
                Serialize(result.Diagnostics.Select(d => new { d.Code, d.Message, d.InstanceId, d.Details })));
            var resources = expected["Analysis"]!["Resources"]!.AsArray().Where(r =>
                r!["Id"]!.GetValue<string>() is "cpu" or "powergrid" or "calibration"
                    or "launcherHardpoints" or "turretHardpoints");
            Equal(new JsonArray(resources.Select(r => r!.DeepClone()).ToArray()),
                Serialize(result.Resources.Select(r =>
                    new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
            Equal(expected["Analysis"]!["Warnings"], Serialize(result.Warnings.Select(w =>
                new { w.Code, w.Message, w.InstanceId, w.Details })));
        }
        Assert.Equal(value.State, replay.State);
        Assert.Equal(value.Qualification!.PermitsUserReads ? EveNativeStaticState.Evaluated
            : EveNativeStaticState.QualificationRejected, value.State);
        ServiceAssertions.Evaluation(value.Evaluation!, replay.Explanation!.Evaluation);
        if (!value.Qualification.PermitsUserReads)
        { Assert.Empty(value.Evaluation!.CompletedRootIndices); Assert.Empty(replay.Explanation.Reads); }
        return value.Qualification;
    }
}
