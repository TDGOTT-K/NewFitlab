using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpStabilizer;

public sealed class WarpStabilizerHostTests
{
    [Theory]
    [InlineData(10998, true)] [InlineData(10998, false)]
    [InlineData(11640, true)] [InlineData(11640, false)]
    public void Default_Host_both_modes_keep_public_bits_original_root_order_and_same_graph(int type, bool active)
    {
        var files = new StaticDataFixture();
        using var fixture = new WarpStabilizerFixture($"host-{type}-{active}", files,
            WarpStabilizerFixture.Request(files, type, active));
        var expected = WarpStabilizerReference.Run(fixture);
        Assert.Null(expected.CompileFailure); Assert.NotNull(expected.Snapshot);
        var application = WarpStabilizerReference.Application(fixture, expected);
        var roots = new StaticAttributeQuery[] { new("module.stab", 105), new("ship", 104),
            new("module.stab", 6), new("module.stab", 73), new("module.stab", 669) };
        var service = new EveNativeStaticService(fixture.Data);
        var result = service.EvaluateOrdinary(fixture.Input, roots);
        var explanation = service.ExplainOrdinaryInitialEvaluation(fixture.Input, roots);
        var output = EveOrdinaryStaticOutput.Serialize(result);
        var explainedOutput = EveOrdinaryStaticExplanationOutput.Serialize(explanation);
        fixture.Bytes("host-output.json", output); fixture.Bytes("host-explanation.json", explainedOutput);
        Assert.Equal(EveNativeStaticState.Evaluated, result.State); Assert.Equal(result.State, explanation.State);
        Assert.True(result.Qualification!.PermitsUserReads);
        Assert.Equal((EveOrdinaryQualificationScope)6, result.Qualification.Scope);
        Assert.Same(result.InstanceAdmission.Plan, result.Application!.Plan!.InstancePlan);
        Assert.Same(result.InstanceAdmission.Plan, result.GraphAdmission!.Query!.InstancePlan);
        Assert.Same(explanation.GraphAdmission!.Query, explanation.Explanation!.Query);
        Assert.Equal(result.GraphAdmission.Query.GraphSha256, explanation.GraphAdmission.Query!.GraphSha256);
        for (var i = 0; i < result.Application.Plan.Expansions.Count; i++)
            Assert.Same(result.Application.Plan.Expansions[i], result.GraphAdmission.Query.Expansions[i]);
        Assert.Equal(application.Plan!.Expansions.Select(e => (e.SourceId, e.EffectId)),
            result.Application.Plan.Expansions.Select(e => (e.SourceId, e.EffectId)));
        var publicEvaluator = new DogmaEvaluator(expected.Snapshot.Graph);
        for (var i = 0; i < roots.Length; i++)
        {
            var actual = result.Evaluation!.Results[i];
            var key = roots[i].ItemId + "/" + roots[i].AttributeId;
            var hasReturnedValue = expected.Traces!.TryGetValue(key, out var trace);
            if (!hasReturnedValue)
            {
                Assert.False(active); Assert.Equal("ship/104", key);
                trace = publicEvaluator.Evaluate(roots[i].ItemId, roots[i].AttributeId);
            }
            Assert.NotNull(trace);
            Assert.Equal(roots[i], actual.Query); Assert.Equal(i, actual.RequestIndex);
            if (!active && roots[i].AttributeId == 104)
            {
                Assert.False(actual.Query.AllowDeclaredDefault);
                Assert.Equal(StaticQueryStatus.DefaultNotAllowed, actual.Status);
                Assert.Null(actual.Value); Assert.Null(actual.ValueBits);
                Assert.Equal(NEngine.Kernel.Attributes.AttributeFault.None, actual.Fault);
                Assert.Equal(trace.Origin, actual.Origin);
                var explained = explanation.Explanation.Evaluation.Results[i];
                Assert.Equal(actual.Status, explained.Status); Assert.Null(explained.ValueBits);
                var allowedRoot = new StaticAttributeQuery("ship", 104, AllowDeclaredDefault: true);
                var allowed = service.EvaluateOrdinary(fixture.Input, [allowedRoot]);
                fixture.Bytes("host-explicit-default.json", EveOrdinaryStaticOutput.Serialize(allowed));
                Assert.Equal(EveNativeStaticState.Evaluated, allowed.State);
                var read = Assert.Single(allowed.Evaluation!.Results);
                Assert.Equal(allowedRoot, read.Query); Assert.Equal(0, read.RequestIndex);
                Assert.Equal(StaticQueryStatus.Success, read.Status);
                Assert.Equal(BitConverter.DoubleToInt64Bits(trace.Value), read.ValueBits);
                Assert.Equal(trace.UnitId, read.Definition!.UnitId); Assert.Equal(trace.Origin, read.Origin);
                continue;
            }
            Assert.Equal(StaticQueryStatus.Success, actual.Status);
            Assert.Equal(BitConverter.DoubleToInt64Bits(trace.Value), actual.ValueBits);
            Assert.Equal(actual.ValueBits, explanation.Explanation.Evaluation.Results[i].ValueBits);
            Assert.Equal(trace.UnitId, actual.Definition!.UnitId); Assert.Equal(trace.Origin, actual.Origin);
        }
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(output), JsonNode.Parse(explainedOutput)!["result"]));
        fixture.Complete();
    }
}
