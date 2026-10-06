using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Energy;

public sealed class EnergyHostTests
{
    [Theory]
    [InlineData(529, true)] [InlineData(529, false)]
    [InlineData(533, true)] [InlineData(533, false)]
    [InlineData(530, true)] [InlineData(530, false)]
    public void Default_Host_keeps_source_bits_scope_graph_and_explanation_identity(int type, bool active)
    {
        var files = new StaticDataFixture();
        using var fixture = new EnergyFixture($"host-{type}-{active}", files,
            EnergyFixture.Request(files, type, active));
        var expected = EnergyReference.Run(fixture); Assert.Null(expected.CompileFailure);
        var application = EnergyReference.Application(fixture, expected);
        var roots = new[] { new StaticAttributeQuery("module.energy", type == 533 ? 97 : 90),
            new("module.energy", 73), new("module.energy", 6), new("module.energy", 54),
            new("module.energy", 2044, AllowDeclaredDefault: true) };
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
        if (type == 529)
        {
            var deniedRoot = new StaticAttributeQuery("module.energy", 2044);
            var denied = service.EvaluateOrdinary(fixture.Input, [deniedRoot]);
            var deniedExplanation = service.ExplainOrdinaryInitialEvaluation(fixture.Input, [deniedRoot]);
            var read = Assert.Single(denied.Evaluation!.Results);
            Assert.Equal(deniedRoot, read.Query); Assert.Equal(0, read.RequestIndex);
            Assert.Equal(StaticQueryStatus.DefaultNotAllowed, read.Status);
            Assert.Null(read.Value); Assert.Null(read.ValueBits);
            Assert.Equal(NEngine.Kernel.Attributes.AttributeFault.None, read.Fault);
            Assert.Equal(read.Status, Assert.Single(deniedExplanation.Explanation!.Evaluation.Results).Status);
        }
        fixture.Complete();
    }

    [Fact]
    public void Host_refuses_invalid_inactive_energy_source_without_graph_or_partial_plan()
    {
        var files = new StaticDataFixture(); PropulsionFixture.Value(files, 533, 97, 0);
        using var fixture = new EnergyFixture("host-invalid", files,
            EnergyFixture.Request(files, 533, active: false));
        var expected = EnergyReference.Run(fixture); Assert.NotNull(expected.CompileFailure);
        var result = new EveNativeStaticService(fixture.Data).EvaluateOrdinary(fixture.Input,
            [new StaticAttributeQuery("module.energy", 97)]);
        fixture.Bytes("host-refusal.json", EveOrdinaryStaticOutput.Serialize(result));
        Assert.NotEqual(EveNativeStaticState.Evaluated, result.State);
        Assert.Null(result.Application!.Plan); Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation);
        Assert.Equal("EVE_ENERGY_ATTRIBUTE", result.Application.Error!.Code);
        Assert.Same(fixture.Data.TypeDogma.Single(d => d.Record.Id == 533).Record,
            Assert.Single(result.Application.Coverage, c => c.EffectId == 6187).TypeDogmaSource);
        fixture.Complete();
    }
}
