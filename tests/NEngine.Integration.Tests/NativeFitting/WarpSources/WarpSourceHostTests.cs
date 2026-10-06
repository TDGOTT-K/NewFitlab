using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

public sealed class WarpSourceHostTests
{
    [Theory]
    [InlineData(3242, true)] [InlineData(3242, false)]
    [InlineData(3244, true)] [InlineData(3244, false)]
    [InlineData(447, true)] [InlineData(447, false)] [InlineData(448, true)] [InlineData(448, false)]
    public void Default_Host_reads_source_strength_without_target_edges_or_stopper_execution(int type, bool active)
    {
        var files = new StaticDataFixture();
        using var fixture = new WarpSourceFixture($"host-{type}-{active}", files,
            WarpSourceFixture.Request(files, type, active));
        var expected = WarpSourceReference.Run(fixture); Assert.Null(expected.CompileFailure);
        var application = WarpSourceReference.Application(fixture, expected);
        var attributes = type is 447 or 448 ? new[] { 105, 73, 6, 54, 1350, 1470 } : [105, 73, 6, 54];
        var roots = attributes.Select(a => new StaticAttributeQuery("module.tackle", a)).ToArray();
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
        Assert.DoesNotContain(result.Application.Plan.Expansions.SelectMany(e => e.Edges),
            e => e.EffectId is 39 or 5934);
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
    public void Invalid_inactive_source_keeps_default_Host_no_plan_and_source_identity()
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaAttributes", 105, row => row["unitID"] = 113);
        using var fixture = new WarpSourceFixture("host-invalid-inactive", files,
            WarpSourceFixture.Request(files, 447, active: false));
        var expected = WarpSourceReference.Run(fixture);
        WarpSourceReference.PublicExceptions(expected, "EVE_WARP_UNIT", "module.tackle/105");
        var native = WarpSourceReference.Native(fixture); Assert.Null(native.Plan);
        var result = new EveNativeStaticService(fixture.Data).EvaluateOrdinary(fixture.Input,
            [new StaticAttributeQuery("module.tackle", 105)]);
        fixture.Bytes("host-refusal.json", EveOrdinaryStaticOutput.Serialize(result));
        Assert.NotEqual(EveNativeStaticState.Evaluated, result.State);
        Assert.Null(result.Application!.Plan); Assert.Null(result.GraphAdmission); Assert.Null(result.Evaluation);
        Assert.Equal("EVE_WARP_ATTRIBUTE", result.Application.Error!.Code);
        var row = Assert.Single(result.Application.Coverage, c => c.EffectId == 5934);
        Assert.Same(fixture.Data.TypeDogma.Single(d => d.Record.Id == 447).Record, row.TypeDogmaSource);
        Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == 5934).Record, row.EffectSource);
        Assert.Same(fixture.Plan.Definitions.Single(d => d.Record.Id == 105).Record,
            row.Error!.Declaration!.Source);
        fixture.Complete();
    }
}
