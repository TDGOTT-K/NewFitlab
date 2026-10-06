using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Propulsion;

public sealed class PropulsionHostTests
{
    [Theory]
    [InlineData(439, false)] [InlineData(439, true)] [InlineData(434, false)] [InlineData(434, true)]
    public void Default_Host_both_modes_use_same_Scope6_graph_and_public_motion_bits(int type, bool active)
    {
        var files = new StaticDataFixture();
        using var fixture = new PropulsionFixture($"host-{type}-{active}", files,
            PropulsionFixture.Natural(files, type, active));
        var expected = PropulsionReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.Analysis);
        var service = new EveNativeStaticService(fixture.Data);
        var roots = Roots();
        var evaluated = service.EvaluateOrdinary(fixture.Input, roots);
        var explained = service.ExplainOrdinaryInitialEvaluation(fixture.Input, roots);
        var output = EveOrdinaryStaticOutput.Serialize(evaluated);
        var explanationOutput = EveOrdinaryStaticExplanationOutput.Serialize(explained);
        fixture.Bytes("host-result.json", output); fixture.Bytes("host-explanation.json", explanationOutput);
        fixture.Bytes("host-output.bin", output); fixture.Bytes("host-explanation-output.bin", explanationOutput);
        Assert.Equal(evaluated.State, explained.State);
        Assert.Equal(output, EveOrdinaryStaticOutput.Serialize(evaluated));
        Assert.Equal(explanationOutput, EveOrdinaryStaticExplanationOutput.Serialize(explained));
        var json = JsonNode.Parse(output)!; var explainJson = JsonNode.Parse(explanationOutput)!;
        Assert.Equal("native-ordinary-static-output-v1", json["format"]!.GetValue<string>());
        Assert.Equal("native-ordinary-static-explanation-output-v1", explainJson["format"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(json, explainJson["result"]));
        if (expected.Snapshot is null)
        {
            Assert.NotEqual(EveNativeStaticState.Evaluated, evaluated.State);
            Assert.Null(evaluated.Evaluation); Assert.Null(explained.Explanation);
            Assert.NotNull(expected.CompileFailure); fixture.Complete(); return;
        }
        Assert.Equal(EveNativeStaticState.Evaluated, evaluated.State);
        Assert.True(evaluated.Qualification!.PermitsUserReads);
        Assert.Equal((EveOrdinaryQualificationScope)6, evaluated.Qualification.Scope);
        Assert.Equal((EveOrdinaryQualificationScope)6, explained.Qualification!.Scope);
        Assert.Same(evaluated.InstanceAdmission.Plan, evaluated.Application!.Plan!.InstancePlan);
        Assert.Same(evaluated.InstanceAdmission.Plan, evaluated.GraphAdmission!.Query!.InstancePlan);
        Assert.Same(explained.GraphAdmission!.Query, explained.Explanation!.Query);
        foreach (var pair in new[] { (evaluated.Application!, evaluated.GraphAdmission.Query),
            (explained.Application!, explained.GraphAdmission.Query!) })
        {
            Assert.Same(fixture.Data, pair.Item1.Plan!.InstancePlan.Data);
            for (var i = 0; i < pair.Item1.Plan.Expansions.Count; i++)
                Assert.Same(pair.Item1.Plan.Expansions[i], pair.Item2.Expansions[i]);
            PropulsionReference.Coverage(fixture, expected.Analysis!, pair.Item1);
            PropulsionReference.Edges(expected.Snapshot.Graph.Modifiers,
                pair.Item2.Expansions.SelectMany(e => e.Edges).ToArray());
            Assert.Equal(PropulsionFormulaTests.GraphIdentity(pair.Item2, expected.Snapshot), pair.Item2.GraphSha256);
        }
        Assert.Equal(evaluated.GraphAdmission.Query.GraphSha256, explained.GraphAdmission.Query!.GraphSha256);
        Assert.Equal(evaluated.Evaluation!.Results.Select(r => (r.ValueBits, r.Status, r.Fault)),
            explained.Explanation.Evaluation.Results.Select(r => (r.ValueBits, r.Status, r.Fault)));
        Assert.Equal(roots.Length, evaluated.Evaluation.Results.Count);
        for (var i = 0; i < roots.Length; i++)
        {
            var key = roots[i].ItemId + "/" + roots[i].AttributeId;
            var actual = evaluated.Evaluation.Results[i]; var reference = expected.Traces![key];
            Assert.Equal(StaticQueryStatus.Success, actual.Status); Assert.Equal(roots[i], actual.Query);
            Assert.Equal(BitConverter.DoubleToInt64Bits(reference.Value), actual.ValueBits);
            Assert.Equal(reference.UnitId, actual.Definition!.UnitId); Assert.Equal(reference.Origin, actual.Origin);
            var value = json["result"]!["evaluation"]!["results"]![i]!;
            Assert.Equal(actual.ValueBits!.Value.ToString("x16"), value["valueBits"]!.GetValue<string>());
        }
        fixture.Complete();
    }

    [Fact]
    public void Propulsion_and_retained_missile_specialization_share_original_application_and_cycle_bits()
    {
        var files = new StaticDataFixture();
        using var fixture = new PropulsionFixture("host-specialization", files,
            PropulsionFixture.Natural(files, 439, missile: true), missile: true);
        var expected = PropulsionReference.Run(fixture);
        Assert.Null(expected.CompileFailure); Assert.NotNull(expected.Snapshot);
        var actual = PropulsionReference.Application(fixture, expected);
        var specialization = Assert.Single(actual.Plan!.Expansions,
            e => e.SourceId == "skill.20211" && e.EffectId == 1851);
        var edge = Assert.Single(specialization.Edges);
        Assert.Equal("module.launcher1", edge.TargetId); Assert.Equal(293, edge.SourceAttribute);
        Assert.Equal(51, edge.TargetAttribute); Assert.Equal(6, edge.Operation);
        Assert.False(edge.PenaltyEligible); Assert.Null(edge.Formula);
        var service = new EveNativeStaticService(fixture.Data);
        var roots = new StaticAttributeQuery[] { new("ship", 4), new("ship", 37), new("module.launcher1", 51),
            new("skill.20211", 293) };
        var host = service.EvaluateOrdinary(fixture.Input, roots);
        Assert.Equal(EveNativeStaticState.Evaluated, host.State);
        Assert.Equal((EveOrdinaryQualificationScope)6, host.Qualification!.Scope);
        for (var i = 0; i < roots.Length; i++)
            Assert.Equal(BitConverter.DoubleToInt64Bits(
                expected.Traces![roots[i].ItemId + "/" + roots[i].AttributeId].Value),
                host.Evaluation!.Results[i].ValueBits);
        fixture.Bytes("host-output.bin", EveOrdinaryStaticOutput.Serialize(host));
        fixture.Complete();
    }

    [Fact]
    public void State_then_skill_then_capability_rejection_keeps_order_and_no_downstream_Host_graph()
    {
        var files = new StaticDataFixture(); var request = PropulsionFixture.Natural(files, overheated: true);
        request["skills"]!["3449"] = 0;
        var overload = PropulsionFixture.Rows(files, "dogmaEffects")
            .Where(r => r["effectCategoryID"]!.GetValue<int>() == 5)
            .Select(r => r["_key"]!.GetValue<int>()).ToHashSet();
        PropulsionFixture.Mutate(files, "typeDogma", 439, row =>
        {
            var effects = row["dogmaEffects"]!.AsArray();
            for (var i = effects.Count - 1; i >= 0; i--)
                if (overload.Contains(effects[i]!["effectID"]!.GetValue<int>())) effects.RemoveAt(i);
        });
        PropulsionFixture.Value(files, 439, 20, 0);
        using var fixture = new PropulsionFixture("host-priority", files, request);
        var expected = PropulsionReference.Run(fixture);
        Assert.Null(expected.AnalyzeFailure); Assert.NotNull(expected.CompileFailure);
        Assert.Equal("MODULE_OVERHEAT_NOT_APPLICABLE", expected.Analysis!.Errors[0].Code);
        var actual = PropulsionReference.Application(fixture, expected);
        Assert.Equal(EveOrdinaryEffectFailure.State, actual.Error!.Category); Assert.Null(actual.Plan);
        Assert.NotEmpty(actual.SkillDiagnostics);
        Assert.Equal(expected.Analysis.Errors[0].Code, actual.Error.Code);
        var state = Assert.Single(actual.StateDiagnostics);
        Assert.Equal(expected.Analysis.Errors[0].Message, state.Message);
        Assert.Equal(expected.Analysis.Errors[0].InstanceId, state.InstanceId);
        Assert.Equal("EVE_PROPULSION_ATTRIBUTE", Assert.Single(actual.Coverage,
            c => c.EffectId == 6731).Error!.Code);
        var service = new EveNativeStaticService(fixture.Data);
        var host = service.EvaluateOrdinary(fixture.Input, Roots());
        var explained = service.ExplainOrdinaryInitialEvaluation(fixture.Input, Roots());
        Assert.Equal(EveNativeStaticState.ApplicationRejected, host.State);
        Assert.Equal(host.State, explained.State); Assert.Null(host.GraphAdmission);
        Assert.Null(host.Evaluation); Assert.Null(explained.Explanation);
        fixture.Bytes("host-output.bin", EveOrdinaryStaticOutput.Serialize(host));
        fixture.Bytes("host-explanation-output.bin", EveOrdinaryStaticExplanationOutput.Serialize(explained));
        fixture.Complete();
    }

    private static StaticAttributeQuery[] Roots() => [new("ship", 4), new("ship", 37), new("ship", 552),
        new("module.propulsion", 20), new("module.propulsion", 567)];
}
