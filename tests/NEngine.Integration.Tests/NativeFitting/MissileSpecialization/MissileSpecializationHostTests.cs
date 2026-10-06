using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

public sealed class MissileSpecializationHostTests
{
    [Theory]
    [InlineData(1)] [InlineData(0)] [InlineData(2)]
    public void Both_default_Host_modes_qualify_natural_specializations_on_same_graph_and_emit_public_cycle_bits(
        int targets)
    {
        using var fixture = new MissileSpecializationFixture("host-natural-" + targets, new StaticDataFixture(),
            MissileSpecializationFixture.Natural(targets));
        var expected = MissileSpecializationReference.Run(fixture);
        Assert.Null(expected.Rejection);
        Assert.Empty(expected.Analysis.Errors); Assert.Empty(expected.Analysis.Warnings);
        var service = new EveNativeStaticService(fixture.Data);
        var users = Users();
        var evaluated = service.EvaluateOrdinary(fixture.Input, users);
        var explained = service.ExplainOrdinaryInitialEvaluation(fixture.Input, users);
        Assert.Equal(EveNativeStaticState.Evaluated, evaluated.State);
        Assert.Equal(EveNativeStaticState.Evaluated, explained.State);
        Assert.True(evaluated.Qualification!.PermitsUserReads); Assert.True(explained.Qualification!.PermitsUserReads);
        Assert.Equal((EveOrdinaryQualificationScope)6, evaluated.Qualification!.Scope);
        Assert.Equal((EveOrdinaryQualificationScope)6, explained.Qualification!.Scope);
        foreach (var pair in new[] { (evaluated.InstanceAdmission.Plan!, evaluated.Application!,
            evaluated.GraphAdmission!.Query!), (explained.InstanceAdmission.Plan!, explained.Application!,
            explained.GraphAdmission!.Query!) })
        {
            Assert.Same(fixture.Data, pair.Item1.Data);
            Assert.Same(pair.Item1, pair.Item2.Plan!.InstancePlan); Assert.Same(pair.Item1, pair.Item3.InstancePlan);
            MissileSpecializationChecks.Coverage(fixture, expected.Analysis, pair.Item2);
            for (var i = 0; i < pair.Item2.Plan.Expansions.Count; i++)
                Assert.Same(pair.Item2.Plan.Expansions[i], pair.Item3.Expansions[i]);
            ReferenceProjection.Edges(expected.Snapshot!, pair.Item3);
            Assert.Equal(MissileSpecializationIdentity.Graph(pair.Item3, expected.Snapshot!), pair.Item3.GraphSha256);
        }
        Assert.Same(explained.GraphAdmission!.Query, explained.Explanation!.Query);
        Assert.Equal(evaluated.GraphAdmission!.Query!.GraphSha256, explained.GraphAdmission.Query!.GraphSha256);
        Assert.Equal(evaluated.Evaluation!.Results.Select(r => (r.ValueBits, r.Status, r.Fault)),
            explained.Explanation.Evaluation.Results.Select(r => (r.ValueBits, r.Status, r.Fault)));
        Assert.Equal(users.Length, evaluated.Evaluation.Results.Count);
        foreach (var result in evaluated.Evaluation.Results)
        {
            var key = result.Query.ItemId + "/" + result.Query.AttributeId;
            Assert.Equal(StaticQueryStatus.Success, result.Status);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.BaseTraces![key].Value), result.ValueBits);
        }
        var output = EveOrdinaryStaticOutput.Serialize(evaluated);
        var explanationOutput = EveOrdinaryStaticExplanationOutput.Serialize(explained);
        fixture.WriteBytes("host-output.bin", output);
        fixture.WriteBytes("host-explanation-output.bin", explanationOutput);
        var json = JsonNode.Parse(output)!;
        Assert.Equal("native-ordinary-static-output-v1", json["format"]!.GetValue<string>());
        var explanation = JsonNode.Parse(explanationOutput)!;
        Assert.Equal("native-ordinary-static-explanation-output-v1", explanation["format"]!.GetValue<string>());
        var values = json["result"]!["evaluation"]!["results"]!.AsArray();
        Assert.Equal(users.Length, values.Count);
        for (var index = 0; index < users.Length; index++)
        {
            var root = users[index];
            var bits = BitConverter.DoubleToInt64Bits(expected.BaseTraces![root.ItemId + "/" + root.AttributeId].Value);
            Assert.Equal(bits.ToString("x16"), values[index]!["valueBits"]!.GetValue<string>());
        }
        Assert.Equal(output, EveOrdinaryStaticOutput.Serialize(evaluated));
        Assert.Equal(explanationOutput, EveOrdinaryStaticExplanationOutput.Serialize(explained));
        Assert.True(JsonNode.DeepEquals(json, explanation["result"]));
        fixture.Complete();
    }

    [Fact]
    public void Default_Host_rejection_keeps_real_skill_errors_and_no_downstream_graph_or_output_values()
    {
        using var fixture = new MissileSpecializationFixture("host-rejected", new StaticDataFixture(),
            MissileSpecializationFixture.Natural(level: 0));
        var expected = MissileSpecializationReference.Run(fixture);
        Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection); Assert.Null(expected.Snapshot);
        var service = new EveNativeStaticService(fixture.Data);
        var evaluated = service.EvaluateOrdinary(fixture.Input, Users());
        var explained = service.ExplainOrdinaryInitialEvaluation(fixture.Input, Users());
        Assert.Equal(EveNativeStaticState.ApplicationRejected, evaluated.State);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, explained.State);
        Assert.Null(evaluated.Application!.Plan); Assert.Null(explained.Application!.Plan);
        Assert.Equal(expected.Analysis.Errors[0].Code, evaluated.Application.Error!.Code);
        Assert.Null(evaluated.GraphAdmission); Assert.Null(explained.GraphAdmission);
        Assert.Null(evaluated.QualificationPlanning); Assert.Null(explained.QualificationPlanning);
        Assert.Null(evaluated.Qualification); Assert.Null(explained.Qualification);
        Assert.Null(evaluated.Evaluation); Assert.Null(explained.Explanation);
        fixture.WriteBytes("host-output.bin", EveOrdinaryStaticOutput.Serialize(evaluated));
        fixture.WriteBytes("host-explanation-output.bin", EveOrdinaryStaticExplanationOutput.Serialize(explained));
        fixture.Complete();
    }

    private static StaticAttributeQuery[] Users() => new[] { "module.launcher1", "module.launcher2",
        "module.launcher3", "module.launcher4", "module.launcher5" }.Select(id => new StaticAttributeQuery(id, 51))
        .Append(new("skill.20211", 293)).ToArray();
}
