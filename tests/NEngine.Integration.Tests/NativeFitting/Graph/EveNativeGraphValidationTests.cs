using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph;

public sealed class EveNativeGraphValidationTests
{
    [Theory]
    [InlineData(0, EveNativeGraphFailure.Selections, "selections")]
    [InlineData(1, EveNativeGraphFailure.Selections, "selections[0]")]
    [InlineData(2, EveNativeGraphFailure.Selections, "selections[0]")]
    [InlineData(3, EveNativeGraphFailure.Selections, "selections[0]")]
    [InlineData(4, EveNativeGraphFailure.Selections, "selections[1]")]
    [InlineData(5, EveNativeGraphFailure.Budget, "selections")]
    [InlineData(6, EveNativeGraphFailure.Queries, "queries")]
    [InlineData(7, EveNativeGraphFailure.Budget, "queries")]
    [InlineData(8, EveNativeGraphFailure.Queries, "queries[0]")]
    [InlineData(9, EveNativeGraphFailure.Queries, "queries[0]")]
    [InlineData(10, EveNativeGraphFailure.Queries, "queries[0]")]
    [InlineData(11, EveNativeGraphFailure.Queries, "queries[1]")]
    [InlineData(12, EveNativeGraphFailure.Budget, "queries")]
    public void InputFailuresPrecedeExpansionAndPreservePositions(int scenario,
        EveNativeGraphFailure category, string path)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        EveNativeEffectSelection[]? selections = [new("absent", 999999)];
        StaticAttributeQuery[]? roots = [new("ship", 37)];
        switch (scenario)
        {
            case 0: selections = null; break;
            case 1: selections = [null!]; break;
            case 2: selections = [new(" ", 9000)]; break;
            case 3: selections = [new("ship", 0)]; break;
            case 4: selections = [new("ship", 9000), new("ship", 9000)]; break;
            case 5: selections = Enumerable.Range(1, 257)
                    .Select(i => new EveNativeEffectSelection("ship", i)).ToArray();
                break;
            case 6: roots = null; break;
            case 7: roots = []; break;
            case 8: roots = [null!]; break;
            case 9: roots = [new("", 37)]; break;
            case 10: roots = [new("ship", 0)]; break;
            case 11: roots = [new("ship", 37), new("ship", 37, true)]; break;
            case 12: roots = Enumerable.Range(1, 257).Select(i => new StaticAttributeQuery("ship", i)).ToArray(); break;
        }
        var result = EveNativeGraphAdmission.Compile(fixture.Plan, fixture.Data, selections!, roots!);
        Assert.False(result.Succeeded); Assert.Null(result.Query); Assert.Empty(result.SemanticBindings);
        Assert.Equal(category, result.Error!.Category); Assert.Equal(path, result.Error.Path);
        if (scenario is >= 1 and <= 4) Assert.Equal(scenario == 4 ? 1 : 0, result.Error.SelectionIndex);
    }

    [Fact]
    public void DataMismatchPrecedesInvalidSelectionsAndQueries()
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var altered = NativeGraphFixture.Files(source: 3); altered.Seal();
        var result = EveNativeGraphAdmission.Compile(fixture.Plan, altered.Admit(), null!, null!);
        Assert.Equal(EveNativeGraphFailure.DataBinding, result.Error!.Category);
        Assert.Null(result.Query); Assert.Empty(result.SemanticBindings);
    }

    [Theory]
    [InlineData("absent", 9000, EveNativeGraphFailure.Effect, "SOURCE_NOT_FOUND")]
    [InlineData("ship", 99999, EveNativeGraphFailure.Effect, "EFFECT_NOT_FOUND")]
    [InlineData("ship", 101, EveNativeGraphFailure.RequiresAdapter, null)]
    public void FailedOrAdapterSelectionsNeverPublishPartialGraphs(string source, int effect,
        EveNativeGraphFailure category, string? code)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var result = EveNativeGraphAdmission.Compile(fixture.Plan, fixture.Data,
            [new("module.gun2", 9000), new(source, effect)], [new("ship", 37)]);
        Assert.False(result.Succeeded); Assert.Null(result.Query); Assert.Equal(1, result.Error!.SelectionIndex);
        Assert.Equal(category, result.Error.Category); Assert.Equal(code, result.Error.EffectError?.Code);
    }

    [Fact]
    public void FullGraphIdentityErrorCannotBeHiddenByUnknownOrMissingQueries()
    {
        var files = NativeGraphFixture.Files(modifiers: [EffectFixture.Modifier(from: 114)]);
        var effects = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("dogmaEffects")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        effects.Add(EffectFixture.Effect(9001, [EffectFixture.Modifier(function: "ItemModifier", from: 114)]));
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        var request = EffectFixture.Request(false);
        request["items"] = new JsonArray(new[] { "a", "b.9001.0.ship", "a.9000.0.module.b" }.Select(id =>
            (JsonNode?)new JsonObject { ["id"] = id, ["typeId"] = 20 }).ToArray());
        using var fixture = new EffectFixture(files, request);
        EveNativeEffectSelection[] selections = [new("module.a", 9000), new("module.a.9000.0.module.b", 9001)];
        var expected = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, selections);
        var duplicate = expected.Graph.Modifiers.GroupBy(m => m.Id).Single(g => g.Count() == 2).Key;
        var result = EveNativeGraphAdmission.Compile(fixture.Plan, fixture.Data, selections,
            [new("absent", 37), new("ship", 547)]);
        Assert.Equal(EveNativeGraphFailure.Graph, result.Error!.Category);
        Assert.Equal(GraphError.Identity, result.Error.GraphError);
        Assert.Equal("modifier:" + duplicate, result.Error.Location); Assert.Null(result.Query);
    }

    [Fact]
    public void EdgeBudgetRejectsTheResponsibleSelectionWithoutTruncation()
    {
        var modifiers = Enumerable.Range(0, 201).Select(_ => EffectFixture.Modifier(from: 114)).ToArray();
        var files = NativeGraphFixture.Files(modifiers: modifiers);
        var request = EffectFixture.Request(false);
        request["items"] = new JsonArray(Enumerable.Range(0, 128).Select(i => (JsonNode?)new JsonObject
            { ["id"] = "m" + i, ["typeId"] = 20 }).ToArray());
        using var fixture = new EffectFixture(files, request);
        var result = EveNativeGraphAdmission.Compile(fixture.Plan, fixture.Data,
            [new("ship", 9000), new("pilot", 9000)], [new("ship", 37)]);
        Assert.Equal(EveNativeGraphFailure.Budget, result.Error!.Category);
        Assert.Equal(1, result.Error.SelectionIndex); Assert.Equal("selections[1]", result.Error.Path);
        Assert.Null(result.Query);
    }

    [Fact]
    public void MaximumRootAndSelectionCountsAreAccepted()
    {
        var files = NativeGraphFixture.Files(modifiers: [EffectFixture.Modifier("structureID")]);
        var effects = new[] { EffectFixture.Effect(101, []) }.Concat(Enumerable.Range(9000, 256)
            .Select(id => EffectFixture.Effect(id, [EffectFixture.Modifier("structureID")]))).ToArray();
        InstanceFixture.Rows(files, "dogmaEffects", effects);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var query = NativeGraphFixture.Query(fixture,
            Enumerable.Range(9000, 256).Select(id => new EveNativeEffectSelection("ship", id)).ToArray(),
            Enumerable.Range(10000, 256).Select(id => new StaticAttributeQuery("ship", id)).ToArray());
        Assert.Equal(256, query.Expansions.Count); Assert.Equal(256, query.Queries.Count);
        Assert.All(query.Evaluate().Results, r => Assert.Equal(StaticQueryStatus.UnknownAttribute, r.Status));
    }

    [Fact]
    public void SemanticDiagnosticsKeepEarlierAndFailingSelectionOrder()
    {
        var modifier = EffectFixture.Modifier(function: "LocationRequiredSkillModifier", domain: "shipID",
            from: 547, target: 37, skill: 3319);
        var files = NativeGraphFixture.Files(effect: 6110, modifiers: [modifier]);
        NativeGraphFixture.SetAttributes(files, 10, (547, 5));
        var effects = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("dogmaEffects")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        effects.Add(EffectFixture.Effect(9000, [EffectFixture.Modifier(
            function: "LocationRequiredSkillModifier", from: 547, skill: 3324)]));
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var good = NativeGraphFixture.Query(fixture, [new("ship", 6110)], [new("charge.gun2", 37)]);
        NativeGraphFixture.Compare(fixture, good);
        EveNativeEffectSelection[] selections = [new("ship", 6110), new("module.gun2", 9000)];
        var result = EveNativeGraphAdmission.Compile(fixture.Plan, fixture.Data, selections, [new("ship", 37)]);
        Assert.Null(result.Query); Assert.Equal(1, result.Error!.SelectionIndex);
        Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", result.Error.EffectError!.Code);
        Assert.Equal(new[] { EveSemanticBindingState.BoundPayload, EveSemanticBindingState.UnverifiedSignature },
            result.SemanticBindings.Select(b => b.BindingState));
        Assert.Equal(good.SemanticBindings[0].SourceId, result.SemanticBindings[0].SourceId);
        Assert.Equal(good.SemanticBindings[0].EffectId, result.SemanticBindings[0].EffectId);
        Assert.Equal(good.SemanticBindings[0].ModifierIndex, result.SemanticBindings[0].ModifierIndex);
        Assert.Equal(good.SemanticBindings[0].TargetAttribute, result.SemanticBindings[0].TargetAttribute);
        Assert.Equal(good.SemanticBindings[0].TargetIds, result.SemanticBindings[0].TargetIds);
        Assert.Equal(good.SemanticBindings[0].ConsumerState, result.SemanticBindings[0].ConsumerState);
        Assert.Equal(good.SemanticBindings[0].ExecutionState, result.SemanticBindings[0].ExecutionState);
        Assert.Equal(good.SemanticBindings[0].RuleVersion, result.SemanticBindings[0].RuleVersion);
        var expected = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, selections,
            "DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED");
        NativeGraphOracle.CompareBindings(expected.Bindings, result.SemanticBindings);
    }
}
