using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.Cli;

[Collection("T119Files")]
public sealed class EveNativeStaticControlTests
{
    [Theory]
    [InlineData("partial")]
    [InlineData("fault")]
    [InlineData("cycle")]
    [InlineData("input")]
    [InlineData("graph")]
    [InlineData("semantic")]
    [InlineData("semantic-reject")]
    [InlineData("empty-selections")]
    public async Task Real_control_process_matches_service_and_independent_frozen_values(string kind)
    {
        var data = NativeGraphFixture.Files(kind == "fault" ? 5 : 2, kind == "fault" ? 0 : 2);
        var requestNode = EffectFixture.Request();
        EveNativeEffectSelection[] selections = [new("module.gun2", 9000)];
        StaticAttributeQuery[] roots = [new("ship", 114), new("ship", 37), new("module.gun2", 114)];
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
                data.Content["tests/fixtures/dogma-bounds-3503375/attributes.jsonl"] =
                    InstanceFixture.Bytes(duplicate);
                break;
            case "cycle":
                InstanceFixture.Rows(data, "dogmaEffects", EffectFixture.Effect(101, []),
                    EffectFixture.Effect(9000, [EffectFixture.Modifier(domain: "itemID", function: "ItemModifier",
                        operation: 2, from: 114, target: 114)]));
                roots = [new("ship", 114), new("module.gun2", 114), new("ship", 37)];
                break;
            case "input": requestNode["omittedSkills"] = 123; roots = []; break;
            case "graph": selections = [new("module.gun2", 9000), new("module.gun2", 9000)]; break;
            case "semantic":
            case "semantic-reject":
                data = EffectFixture.Control(6110, [EffectFixture.Modifier(
                    function: "LocationRequiredSkillModifier", skill: 3319)]);
                NativeGraphFixture.SetAttributes(data, 10, (547, 5));
                selections = [new("ship", 6110)];
                roots = [new("charge.gun2", 37), new("charge.gun10", 37)];
                if (kind == "semantic-reject")
                {
                    var rows = NEngine.Integration.Tests.EveStaticData.StaticDataFixture.Lines(
                        data.Content[NEngine.Integration.Tests.EveStaticData.StaticDataFixture
                            .MainPath("dogmaEffects")]).Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
                    rows.Add(EffectFixture.Effect(9000, [EffectFixture.Modifier(
                        function: "LocationRequiredSkillModifier", skill: 3319)]));
                    InstanceFixture.Rows(data, "dogmaEffects", rows.ToArray());
                    selections = [new("ship", 6110), new("ship", 9000)];
                }
                break;
            case "empty-selections": selections = []; break;
        }
        using var frozen = new EffectFixture(data, kind == "input" ? EffectFixture.Request() : requestNode);
        var request = InstanceFixture.Bytes(requestNode);
        using var files = new FileFixture(data, request, selections, roots);
        var expected = ServiceAssertions.Check(new(frozen.Data), request, selections, roots,
            kind == "semantic-reject" ? null : frozen.Store);
        if (kind == "input") Assert.Equal(EveNativeStaticState.InstanceRejected, expected.State);
        else if (kind is "graph" or "semantic-reject")
        {
            Assert.Equal(EveNativeStaticState.GraphRejected, expected.State);
            if (kind == "semantic-reject")
            {
                var independent = NativeGraphOracle.Assemble(frozen.Plan, frozen.Store, selections,
                    "DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED");
                NativeGraphOracle.CompareBindings(independent.Bindings, expected.GraphAdmission!.SemanticBindings);
                Assert.Equal(2, expected.GraphAdmission.SemanticBindings.Count);
            }
        }
        else
        {
            var values = expected.Evaluation!;
            if (kind == "fault")
            {
                Assert.Equal(1, values.FirstFaultIndex);
                Assert.Equal(StaticQueryStatus.Success, values.Results[0].Status);
                Assert.Equal(StaticQueryStatus.ArithmeticFault, values.Results[1].Status);
                Assert.Equal(StaticQueryStatus.NotEvaluated, values.Results[2].Status);
            }
            if (kind == "cycle")
            {
                Assert.Equal(1, values.UnsupportedQueryIndex);
                Assert.Equal(StaticQueryStatus.UnsupportedCycle, values.Results[1].Status);
                Assert.Equal(StaticQueryStatus.NotEvaluated, values.Results[2].Status);
            }
            if (kind == "partial")
            {
                Assert.Equal(long.MinValue, values.Results[0].ValueBits);
                Assert.Equal(0L, values.Results[1].ValueBits);
                Assert.Equal(long.MinValue, values.Results[2].ValueBits);
                Assert.Equal(0L, values.Results[3].ValueBits);
                Assert.Equal(new[] { StaticQueryStatus.DefaultNotAllowed, StaticQueryStatus.MissingValue,
                    StaticQueryStatus.UnknownItem, StaticQueryStatus.UnknownAttribute },
                    values.Results.Skip(4).Take(4).Select(v => v.Status));
                Assert.Equal(2, values.Results[8].Definition!.Record.Sources.Count);
                Assert.Equal(new[] { StaticDataFixture.MainPath("dogmaAttributes"),
                    "tests/fixtures/dogma-bounds-3503375/attributes.jsonl" },
                    values.Results[8].Definition!.Record.Sources.Select(s => s.File.Path));
                Assert.Equal(1, values.Results[8].Definition!.Record.Sources[1].Line);
                Assert.Equal(1, values.Results[2].Definition!.UnitId);
            }
            if (kind == "semantic") Assert.Single(expected.GraphAdmission!.SemanticBindings);
            if (kind == "empty-selections") Assert.Empty(expected.GraphAdmission!.Query!.Expansions);
        }
        var before = files.Snapshot();
        var actual = await FileFixture.Process(files.Arguments);
        FileFixture.Output(expected, actual.ExitCode, actual.Output);
        files.Unchanged(before);
    }
}
