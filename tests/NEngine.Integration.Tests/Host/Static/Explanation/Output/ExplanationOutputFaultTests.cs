using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Explanation.Output;

public sealed class ExplanationOutputFaultTests
{
    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void AllOperationsSerializeActualFrozenApplications(int operation)
    {
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(NativeGraphFixture.Files(operation), request);
        var result = OutputControl.Check(fixture, request, [new("module.gun2", 9000), new("module.gun10", 9000)],
            [new("ship", 37)]);
        Assert.Equal(2, result.Explanation!.Events.Count(e => e.ReplayEvent.Kind == AttributeReplayKind.Apply));
    }

    [Theory]
    [InlineData("source", AttributeFault.DefaultMissing)]
    [InlineData("assignment", AttributeFault.AssignmentConflict)]
    [InlineData("ranking", AttributeFault.DivideByZero)]
    [InlineData("bound-range", AttributeFault.BoundRange)]
    [InlineData("bound-source", AttributeFault.DefaultMissing)]
    public void FaultFieldsAndUnreadPrecomputedSuffixArePreserved(string scenario, AttributeFault expected)
    {
        var operation = scenario == "assignment" ? -1 : scenario == "ranking" ? 5 : 2;
        var files = NativeGraphFixture.Files(operation, scenario == "ranking" ? 0 : 2,
            hasSource: scenario != "source");
        if (scenario == "assignment")
        {
            var rows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("typeDogma")])
                .Select(l => JsonNode.Parse(l)!.AsObject()).Where(r => r["_key"]!.GetValue<int>() != 30).ToList();
            rows.Add(InstanceFixture.Dogma(30, (114, -0.0)));
            InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
            NativeGraphFixture.SetAttributes(files, 20, (114, 0.0));
        }
        if (scenario == "ranking") NativeGraphFixture.Definitions(files,
            d => d.Single(r => r["_key"]!.GetValue<int>() == 37)["stackable"] = false);
        if (scenario.StartsWith("bound", StringComparison.Ordinal))
        {
            NativeGraphFixture.Definitions(files, d =>
            {
                var row = d.Single(r => r["_key"]!.GetValue<int>() == 37);
                row["minAttributeID"] = 116; row["maxAttributeID"] = 117;
            });
            if (scenario == "bound-range") NativeGraphFixture.SetAttributes(files, 10, (116, 30), (117, 20));
        }
        var request = EffectFixture.Request();
        using var fixture = new EffectFixture(files, request);
        EveNativeEffectSelection[] selections = scenario == "assignment"
            ? [new("module.gun2", 9000), new("charge.gun2", 9000)] : [new("module.gun2", 9000)];
        var result = OutputControl.Check(fixture, request, selections,
            [new("pilot", 192), new("ship", 37), new("ship", 114), new("missing", 37), new("ship", 99999)]);
        var explanation = result.Explanation!;
        Assert.Equal(expected, explanation.Reads[1].Result.Fault);
        Assert.Equal(new[] { 0, 1 }, explanation.Reads.Select(r => r.RequestIndex));
        Assert.Equal(StaticQueryStatus.NotEvaluated, explanation.Evaluation.Results[2].Status);
        Assert.Contains(explanation.Slots, s => s.Key.Attribute == 114 && s.Key.Item == "ship"
            && s.ReplaySlot.Fault == AttributeFault.None);
        Assert.Contains(explanation.Events, e => e.ReplayEvent.Fault == expected);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void FiniteDataProducesRealPositiveAndNegativeInfinityAttempts(bool negative)
    {
        var value = negative ? -double.MaxValue : double.MaxValue;
        var files = NativeGraphFixture.Files(2, value);
        NativeGraphFixture.SetAttributes(files, 10, (37, value));
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(files, request);
        var result = OutputControl.Check(fixture, request, [new("module.gun2", 9000)],
            [new("ship", 37), new("pilot", 192)], nonFinite: true);
        var explanation = result.Explanation!;
        var read = Assert.Single(explanation.Reads);
        Assert.Equal(StaticQueryStatus.ArithmeticFault, read.Result.Status);
        Assert.Equal(AttributeFault.NonFinite, read.Result.Fault);
        Assert.Null(read.Result.Value); Assert.Equal(0, explanation.Evaluation.FirstFaultIndex);
        Assert.Equal(StaticQueryStatus.NotEvaluated, explanation.Evaluation.Results[1].Status);
        var apply = Assert.Single(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Apply);
        Assert.Equal(AttributeFault.NonFinite, apply.ReplayEvent.Fault);
        StaticDataFixture.Bits(value, apply.ReplayEvent.Input);
        StaticDataFixture.Bits(value, apply.ReplayEvent.Operand);
        var infinity = negative ? double.NegativeInfinity : double.PositiveInfinity;
        StaticDataFixture.Bits(infinity, apply.ReplayEvent.Result);
        Assert.NotNull(apply.Modifier);
        Assert.Null(apply.ReplayEvent.RelatedSlot); Assert.Null(apply.RelatedKey);
        using var json = JsonDocument.Parse(ExplanationOutputAssertions.Check(result));
        var action = Assert.Single(json.RootElement.GetProperty("explanation").GetProperty("events")
            .EnumerateArray(), e => e.GetProperty("kind").GetString() == "Apply");
        Assert.Equal(JsonValueKind.Null, action.GetProperty("result").ValueKind);
        Assert.Equal(JsonValueKind.Null, action.GetProperty("relatedKey").ValueKind);
        Assert.Equal(negative ? "fff0000000000000" : "7ff0000000000000",
            action.GetProperty("resultBits").GetString());
        Assert.Equal(negative ? "negativeInfinity" : "positiveInfinity",
            action.GetProperty("resultClass").GetString());
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void SourceAndRankingPriorityDoNotInventAssignmentActions(bool missing)
    {
        var files = NativeGraphFixture.Files(modifiers:
        [EffectFixture.Modifier(function: "ItemModifier", operation: -1, from: 114, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", operation: 5, from: 116, target: 37)]);
        NativeGraphFixture.SetAttributes(files, 20, (114, 0.0));
        if (!missing) NativeGraphFixture.SetAttributes(files, 20, (116, 0.0));
        NativeGraphFixture.SetAttributes(files, 30, (114, -0.0), (116, 1));
        NativeGraphFixture.Definitions(files,
            d => d.Single(r => r["_key"]!.GetValue<int>() == 37)["stackable"] = false);
        var request = EffectFixture.Request();
        using var fixture = new EffectFixture(files, request);
        var result = OutputControl.Check(fixture, request, [new("module.gun2", 9000), new("charge.gun2", 9000)],
            [new("ship", 37)]);
        Assert.Equal(missing ? AttributeFault.DefaultMissing : AttributeFault.DivideByZero,
            Assert.Single(result.Explanation!.Reads).Result.Fault);
        Assert.DoesNotContain(result.Explanation.Events, e => e.ReplayEvent.Kind
            is AttributeReplayKind.AssignmentCheck or AttributeReplayKind.Apply);
    }
}
