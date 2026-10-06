using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Disruption;

public sealed class DisruptionHostTests
{
    [Theory]
    [InlineData(1968, true)] [InlineData(1968, false)]
    [InlineData(1969, true)] [InlineData(1969, false)]
    [InlineData(2108, true)] [InlineData(2108, false)]
    [InlineData(37543, true)] [InlineData(37543, false)]
    public void Default_Host_keeps_source_bits_scope_graph_and_explanation_identity(int type, bool active)
    {
        var files = new StaticDataFixture();
        using var fixture = new DisruptionFixture($"host-{type}-{active}", files,
            DisruptionFixture.Request(files, type, active));
        var expected = DisruptionReference.Run(fixture); Assert.Null(expected.CompileFailure);
        var application = DisruptionReference.Application(fixture, expected);
        var channel = type is 1968 or 1969 ? 309 : type == 2108 ? 767 : 596;
        var roots = new[] { new StaticAttributeQuery("module.disrupt", channel),
            new("module.disrupt", 73), new("module.disrupt", 6), new("module.disrupt", 54),
            new("module.disrupt", 2044, AllowDeclaredDefault: true) };
        var service = new EveNativeStaticService(fixture.Data);
        var result = service.EvaluateOrdinary(fixture.Input, roots);
        var explanation = service.ExplainOrdinaryInitialEvaluation(fixture.Input, roots);
        var output = EveOrdinaryStaticOutput.Serialize(result);
        var explained = EveOrdinaryStaticExplanationOutput.Serialize(explanation);
        fixture.Bytes("host-output.json", output); fixture.Bytes("host-explanation.json", explained);
        Assert.Equal(EveNativeStaticState.Evaluated, result.State); Assert.Equal(result.State, explanation.State);
        Assert.True(result.Qualification!.PermitsUserReads);
        Assert.Equal((EveOrdinaryQualificationScope)6, result.Qualification.Scope);
        Assert.Same(result.InstanceAdmission.Plan, result.Application!.Plan!.InstancePlan);
        Assert.Same(result.InstanceAdmission.Plan, result.GraphAdmission!.Query!.InstancePlan);
        Assert.Same(explanation.GraphAdmission!.Query, explanation.Explanation!.Query);
        Assert.Equal(result.GraphAdmission.Query.GraphSha256, explanation.GraphAdmission.Query!.GraphSha256);
        Assert.Equal(application.Plan!.Expansions.Select(e => (e.SourceId, e.EffectId)),
            result.Application.Plan.Expansions.Select(e => (e.SourceId, e.EffectId)));
        for (var i = 0; i < result.Application.Plan.Expansions.Count; i++)
            Assert.Same(result.Application.Plan.Expansions[i], result.GraphAdmission.Query.Expansions[i]);
        for (var i = 0; i < roots.Length; i++)
        {
            var actual = result.Evaluation!.Results[i];
            var trace = expected.Traces![roots[i].ItemId + "/" + roots[i].AttributeId];
            Assert.Equal(roots[i], actual.Query); Assert.Equal(i, actual.RequestIndex);
            Assert.Equal(StaticQueryStatus.Success, actual.Status);
            Assert.Equal(BitConverter.DoubleToInt64Bits(trace.Value), actual.ValueBits);
            Assert.Equal(actual.ValueBits, explanation.Explanation.Evaluation.Results[i].ValueBits);
            Assert.Equal(trace.UnitId, actual.Definition!.UnitId); Assert.Equal(trace.Origin, actual.Origin);
        }
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(output), JsonNode.Parse(explained)!["result"]));
        fixture.Complete();
    }

    [Fact]
    public void Host_refuses_invalid_inactive_disrupt_source_without_graph_or_partial_plan()
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 2108, 73, 0);
        using var fixture = new DisruptionFixture("host-invalid", files,
            DisruptionFixture.Request(files, 2108, active: false));
        var expected = DisruptionReference.Run(fixture); Assert.NotNull(expected.CompileFailure);
        var result = new EveNativeStaticService(fixture.Data).EvaluateOrdinary(fixture.Input,
            [new StaticAttributeQuery("module.disrupt", 73)]);
        fixture.Bytes("host-refusal.json", EveOrdinaryStaticOutput.Serialize(result));
        Assert.NotEqual(EveNativeStaticState.Evaluated, result.State);
        Assert.Null(result.Application!.Plan); Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation);
        Assert.Equal("EVE_DISRUPTION_VALUE", result.Application.Error!.Code);
        Assert.Same(fixture.Data.TypeDogma.Single(d => d.Record.Id == 2108).Record,
            Assert.Single(result.Application.Coverage, c => c.EffectId == 6424).TypeDogmaSource);
        fixture.Complete();
    }

    [Theory]
    [InlineData(1968, 29013)] [InlineData(2108, 29005)] [InlineData(37543, 40334)]
    public void Valid_frozen_scripted_fit_still_stops_at_existing_Host_charge_capability(int type, int script)
    {
        var files = new StaticDataFixture(); var request = DisruptionFixture.Request(files, type);
        request["items"]![0]!["chargeTypeId"] = script;
        using var fixture = new DisruptionFixture($"script-{type}-{script}", files, request);
        var expected = DisruptionReference.Run(fixture); Assert.Null(expected.CompileFailure);
        var roots = new[] { new StaticAttributeQuery("module.disrupt", 73) };
        var service = new EveNativeStaticService(fixture.Data);
        var actual = service.EvaluateOrdinary(fixture.Input, roots);
        var explained = service.ExplainOrdinaryInitialEvaluation(fixture.Input, roots);
        fixture.Bytes("host-script.json", EveOrdinaryStaticOutput.Serialize(actual));
        fixture.Bytes("host-script-explanation.json", EveOrdinaryStaticExplanationOutput.Serialize(explained));
        Assert.Equal(EveNativeStaticState.ChargeRejected, actual.State); Assert.Equal(actual.State, explained.State);
        Assert.Null(actual.Application); Assert.Null(actual.GraphAdmission); Assert.Null(actual.Evaluation);
        var charge = actual.ChargeValidation!;
        Assert.Equal(EveOrdinaryChargeStatus.Unsupported, charge.Status);
        Assert.Equal("ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED", charge.Failure!.Code);
        Assert.Equal("Loaded pair is outside ordinary charge capability.", charge.Failure.Message);
        Assert.Null(charge.Failure.Details); Assert.Null(charge.Failure.Issues);
        Assert.Same(actual.InstanceAdmission.Plan!.Instances.Single(i => i.Id == "module.disrupt"),
            charge.Failure.Pair.Module);
        fixture.Complete();
    }
}

