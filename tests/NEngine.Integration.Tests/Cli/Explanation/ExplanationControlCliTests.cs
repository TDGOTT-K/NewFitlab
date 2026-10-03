using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.Host.Static.Explanation.Output;
using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files.Explanation;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Explanation;

[Collection("T119Files")]
public sealed class ExplanationControlCliTests
{
    [Theory]
    [InlineData("partial")]
    [InlineData("fault")]
    [InlineData("cycle")]
    [InlineData("input")]
    [InlineData("graph")]
    [InlineData("duplicate-roots")]
    [InlineData("empty-roots")]
    [InlineData("empty-compiled")]
    [InlineData("no-selections")]
    [InlineData("positive-infinity")]
    [InlineData("negative-infinity")]
    public async Task Actual_process_retains_status_pending_and_only_actual_reads(string kind)
    {
        var nonFinite = kind.EndsWith("infinity", StringComparison.Ordinal);
        var source = kind == "negative-infinity" ? -double.MaxValue : nonFinite ? double.MaxValue
            : kind == "fault" ? 0 : 2;
        var data = NativeGraphFixture.Files(kind == "fault" ? 5 : 2, source);
        var node = EffectFixture.Request();
        EveNativeEffectSelection[] selections = [new("module.gun2", 9000)];
        StaticAttributeQuery[] roots = [new("ship", 114), new("ship", 37), new("module.gun2", 114)];
        if (nonFinite) NativeGraphFixture.SetAttributes(data, 10, (37, source));
        switch (kind)
        {
            case "partial":
                NativeGraphFixture.SetAttributes(data, 20, (116, 0));
                NativeGraphFixture.Definitions(data, rows =>
                {
                    var minus = InstanceFixture.Attribute(5000, 1); minus["defaultValue"] = -0.0;
                    var plus = InstanceFixture.Attribute(5002); plus["defaultValue"] = 0;
                    rows.Add(minus); rows.Add(InstanceFixture.Attribute(5001)); rows.Add(plus);
                });
                roots = [new("ship", 114), new("module.gun2", 116), new("ship", 5000, true),
                    new("ship", 5002, true), new("module.gun2", 5000), new("ship", 5001, true),
                    new("absent", 37), new("ship", 99999), new("ship", 37)];
                var duplicate = StaticDataFixture.Lines(data.Content[StaticDataFixture.MainPath("dogmaAttributes")])
                    .Select(l => JsonNode.Parse(l)!).Single(r => r["_key"]!.GetValue<int>() == 37);
                data.Content["tests/fixtures/dogma-bounds-3503375/attributes.jsonl"] = InstanceFixture.Bytes(duplicate);
                break;
            case "cycle":
                InstanceFixture.Rows(data, "dogmaEffects", EffectFixture.Effect(101, []),
                    EffectFixture.Effect(9000, [EffectFixture.Modifier(domain: "itemID", function: "ItemModifier",
                        operation: 2, from: 114, target: 114)]));
                roots = [new("ship", 114), new("module.gun2", 114), new("ship", 37)];
                break;
            case "input": node["omittedSkills"] = 123; roots = []; break;
            case "graph": selections = [new("module.gun2", 9000), new("module.gun2", 9000)]; break;
            case "empty-roots": roots = []; break;
            case "duplicate-roots": roots = [new("ship", 37), new("ship", 37, true)]; break;
            case "empty-compiled": roots = [new("absent", 37), new("ship", 99999)]; break;
            case "no-selections": selections = []; break;
        }
        using var fixture = new EffectFixture(data, kind == "input" ? EffectFixture.Request() : node);
        EveNativeStaticExplanationResult expected;
        if (kind is "input" or "graph" or "empty-roots" or "duplicate-roots")
        {
            var service = new EveNativeStaticService(fixture.Data);
            var ordinary = ServiceAssertions.Check(service, InstanceFixture.Bytes(node), selections, roots);
            expected = EveNativeStaticExplanation.ExplainInitialEvaluation(service, InstanceFixture.Bytes(node),
                selections, roots);
            Assert.Equal(ordinary.State, expected.State);
            Assert.Equal(ordinary.InstanceAdmission.Error, expected.InstanceAdmission.Error);
            Assert.Equal(ordinary.GraphAdmission?.Error, expected.GraphAdmission?.Error);
            Assert.Null(expected.Explanation);
            Assert.Equal(kind == "input" ? EveNativeStaticState.InstanceRejected : EveNativeStaticState.GraphRejected,
                expected.State);
            if (kind == "empty-roots") Assert.Equal("Budget", expected.GraphAdmission!.Error!.Category.ToString());
            if (kind == "duplicate-roots") Assert.Equal("Queries", expected.GraphAdmission!.Error!.Category.ToString());
        }
        else expected = OutputControl.Check(fixture, node, selections, roots, nonFinite);
        CheckControl(kind, expected);
        using var files = new FileFixture(data, InstanceFixture.Bytes(node), selections, roots);
        var before = files.Snapshot();
        var process = await FileFixture.Process(ExplanationFilesAssertions.Arguments(files));
        ExplanationFilesAssertions.Output(expected, process.ExitCode, process.Output);
        var host = ExplanationFilesAssertions.Explain(files);
        Assert.Equal(host.ExitCode, process.ExitCode); Assert.Equal(host.Output, process.Output);
        if (nonFinite)
        {
            using var document = JsonDocument.Parse(process.Output);
            var apply = Assert.Single(document.RootElement.GetProperty("explanation").GetProperty("events")
                .EnumerateArray(), e => e.GetProperty("kind").GetString() == "Apply"
                    && e.GetProperty("resultClass").GetString() == (source > 0
                        ? "positiveInfinity" : "negativeInfinity"));
            Assert.Equal(JsonValueKind.Null, apply.GetProperty("result").ValueKind);
            Assert.Equal(source > 0 ? "7ff0000000000000" : "fff0000000000000",
                apply.GetProperty("resultBits").GetString());
        }
        files.Unchanged(before);
    }

    private static void CheckControl(string kind, EveNativeStaticExplanationResult expected)
    {
        if (expected.Explanation is not { } explanation) return;
        var values = explanation.Evaluation;
        if (kind is "fault" or "positive-infinity" or "negative-infinity")
        {
            Assert.Equal(1, values.FirstFaultIndex); Assert.Equal(new[] { 0 }, values.CompletedRootIndices);
            Assert.Equal(StaticQueryStatus.Success, values.Results[0].Status);
            Assert.Equal(StaticQueryStatus.ArithmeticFault, values.Results[1].Status);
            Assert.Equal(StaticQueryStatus.NotEvaluated, values.Results[2].Status);
            Assert.Equal(kind == "fault" ? AttributeFault.DivideByZero : AttributeFault.NonFinite,
                values.Results[1].Fault);
            Assert.Equal(new[] { 0, 1 }, explanation.Reads.Select(r => r.RequestIndex));
            Assert.Contains(explanation.Slots, s => s.Key == values.Results[2].Query.Key);
        }
        if (kind == "cycle")
        {
            Assert.Equal(1, values.UnsupportedQueryIndex);
            Assert.Equal(StaticQueryStatus.UnsupportedCycle, values.Results[1].Status);
            Assert.Equal(StaticQueryStatus.NotEvaluated, values.Results[2].Status);
            Assert.Equal(new[] { 0 }, explanation.Reads.Select(r => r.RequestIndex));
        }
        if (kind == "partial")
        {
            Assert.Equal(new long?[] { long.MinValue, 0, long.MinValue, 0 },
                values.Results.Take(4).Select(v => v.ValueBits));
            Assert.Equal(new[] { StaticQueryStatus.DefaultNotAllowed, StaticQueryStatus.MissingValue,
                StaticQueryStatus.UnknownItem, StaticQueryStatus.UnknownAttribute },
                values.Results.Skip(4).Take(4).Select(v => v.Status));
            Assert.Equal(new[] { 0, 1, 2, 3, 8 }, explanation.Reads.Select(r => r.RequestIndex));
            Assert.Equal(2, values.Results[8].Definition!.Record.Sources.Count);
        }
        if (kind == "empty-compiled")
        { Assert.Empty(explanation.Events); Assert.Empty(explanation.Slots); Assert.Empty(explanation.Reads); }
        if (kind == "no-selections")
        {
            Assert.Empty(explanation.Query.Expansions);
            Assert.DoesNotContain(explanation.Events, e => e.Modifier is not null);
            Assert.All(values.Results, v => Assert.Equal(StaticQueryStatus.Success, v.Status));
        }
    }
}
