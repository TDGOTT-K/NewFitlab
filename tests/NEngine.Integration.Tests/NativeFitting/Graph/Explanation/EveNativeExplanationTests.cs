using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Explanation;

public sealed class EveNativeExplanationTests
{
    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void EveryOperationMapsActualApplyToFrozenStep(int operation)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(operation), EffectFixture.Request(false));
        var explanation = Check(fixture, [new("module.gun2", 9000), new("module.gun10", 9000)],
            [new("ship", 37)]);
        Assert.Equal(2, explanation.Events.Count(e => e.ReplayEvent.Kind == AttributeReplayKind.Apply));
        Assert.DoesNotContain(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Formula);
    }

    [Fact]
    public void DependenciesKeepOriginalWrappersEvenWhenNotDirectlyQueried()
    {
        var files = NativeGraphFixture.Files(modifiers:
        [EffectFixture.Modifier(function: "ItemModifier", operation: 2, from: 114, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", operation: 2, from: 37, target: 116)]);
        NativeGraphFixture.SetAttributes(files, 10, (116, 20));
        using var fixture = new EffectFixture(files, EffectFixture.Request(false));
        var query = NativeGraphFixture.Query(fixture, [new("ship", 9000)], [new("ship", 116)]);
        var frozen = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, query.Selections);
        Assert.All(frozen.Graph.Modifiers, edge =>
        { Assert.Equal("ship", edge.SourceId); Assert.Equal("ship", edge.TargetId); });
        Assert.Equal(new[] { (114, 37), (37, 116) },
            frozen.Graph.Modifiers.Select(edge => (edge.SourceAttribute, edge.TargetAttribute)));
        var explanation = ExplanationAssertions.Check(query, frozen.Graph, frozen.Bindings);
        var dependency = Assert.Single(explanation.Events, e => e.Key.Attribute == 37
            && e.ReplayEvent.Kind == AttributeReplayKind.Apply);
        Assert.DoesNotContain(explanation.Evaluation.Results.SelectMany(r => r.Modifiers),
            e => ReferenceEquals(e, dependency.Modifier));
        var again = query.ExplainInitialEvaluation();
        Assert.Same(dependency.Modifier, Assert.Single(again.Events, e => e.Key.Attribute == 37
            && e.ReplayEvent.Kind == AttributeReplayKind.Apply).Modifier);
    }

    [Fact]
    public void FaultStopsReadsButRetainsPrecomputedSuffixAndPrescreenResults()
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(5, source: 0), EffectFixture.Request(false));
        var explanation = Check(fixture, [new("module.gun2", 9000)],
            [new("pilot", 192), new("ship", 37), new("ship", 114), new("absent", 37), new("ship", 99999)]);
        Assert.Equal(new[] { 0, 1 }, explanation.Reads.Select(r => r.RequestIndex));
        Assert.Equal(1, explanation.Evaluation.FirstFaultIndex);
        Assert.Equal(StaticQueryStatus.NotEvaluated, explanation.Evaluation.Results[2].Status);
        Assert.Contains(explanation.Slots, s => s.Key == new NEngine.Dogma.AttributeKey("ship", 114)
            && s.ReplaySlot.Fault == AttributeFault.None);
        Assert.Equal(StaticQueryStatus.UnknownItem, explanation.Evaluation.Results[3].Status);
        Assert.Equal(StaticQueryStatus.UnknownAttribute, explanation.Evaluation.Results[4].Status);
        Assert.DoesNotContain(explanation.Events, e => e.Key.Attribute == 37
            && e.ReplayEvent.Kind == AttributeReplayKind.Apply);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void DeclaredDefaultAndMissingBaseCarryDifferentSources(bool declaredDefault)
    {
        var files = NativeGraphFixture.Files(targetBase: false);
        NativeGraphFixture.Definitions(files, definitions =>
        {
            var row = definitions.Single(d => d["_key"]!.GetValue<int>() == 37);
            if (declaredDefault) row["defaultValue"] = -0.0;
            row["unitID"] = 0;
        });
        InstanceFixture.Rows(files, "dogmaUnits", new JsonObject { ["_key"] = 0, ["name"] = "Identity zero" },
            new JsonObject { ["_key"] = 1, ["name"] = "Meter" });
        using var fixture = new EffectFixture(files, EffectFixture.Request(false));
        var explanation = Check(fixture, [new("module.gun2", 9000)], [new("ship", 37)]);
        var slot = Assert.Single(explanation.Slots, s => s.Key.Attribute == 37);
        Assert.Null(slot.ExplicitValue); Assert.Equal(0, slot.Unit!.Record.Id);
        Assert.Same(declaredDefault ? slot.Definition.Record : null, slot.BaseSource);
        Assert.Equal(declaredDefault ? "declared_dogma_default" : null, slot.Origin);
        Assert.Equal(declaredDefault ? AttributeFault.None : AttributeFault.DefaultMissing, slot.ReplaySlot.Fault);
    }

    [Fact]
    public void NoCompiledRootsProducesNoEventsOrReadsAndKeepsAllPrescreenStatuses()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, d => d.Single(r => r["_key"]!.GetValue<int>() == 116)
            ["defaultValue"] = -0.0);
        using var fixture = new EffectFixture(files, EffectFixture.Request(false));
        var empty = Check(fixture, [],
            [new("ship", 116), new("ship", 117), new("missing", 37), new("ship", 99999)]);
        Assert.Empty(empty.Slots); Assert.Empty(empty.Events); Assert.Empty(empty.Reads);
        Assert.Equal(new[] { StaticQueryStatus.DefaultNotAllowed, StaticQueryStatus.MissingValue,
            StaticQueryStatus.UnknownItem, StaticQueryStatus.UnknownAttribute },
            empty.Evaluation.Results.Select(r => r.Status));
        var allowed = Check(fixture, [], [new("ship", 116, true), new("ship", 114)]);
        Assert.Equal(long.MinValue, allowed.Reads[0].Result.ValueBits);
        Assert.Equal(long.MinValue, allowed.Reads[1].Result.ValueBits);
        Assert.NotNull(allowed.Slots.Single(s => s.Key.Attribute == 114).ExplicitValue);
    }

    [Theory]
    [InlineData("source", AttributeFault.DefaultMissing)]
    [InlineData("assignment", AttributeFault.AssignmentConflict)]
    [InlineData("ranking", AttributeFault.DivideByZero)]
    [InlineData("bound-range", AttributeFault.BoundRange)]
    [InlineData("bound-source", AttributeFault.DefaultMissing)]
    public void FaultStagesMatchFrozenAndDoNotFabricateApplications(string scenario, AttributeFault expected)
    {
        var operation = scenario == "assignment" ? -1 : scenario == "ranking" ? 5 : 2;
        var files = NativeGraphFixture.Files(operation, scenario == "ranking" ? 0 : 2,
            hasSource: scenario != "source");
        if (scenario == "assignment")
        {
            var row = InstanceFixture.Dogma(30, (114, -0.0));
            var rows = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("typeDogma")])
                .Select(l => JsonNode.Parse(l)!.AsObject()).Where(r => r["_key"]!.GetValue<int>() != 30).ToList();
            rows.Add(row); InstanceFixture.Rows(files, "typeDogma", rows.ToArray());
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
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        EveNativeEffectSelection[] selections = scenario == "assignment"
            ? [new("module.gun2", 9000), new("charge.gun2", 9000)] : [new("module.gun2", 9000)];
        var explanation = Check(fixture, selections, [new("ship", 37), new("pilot", 192)]);
        Assert.Equal(expected, explanation.Reads[0].Result.Fault); Assert.Single(explanation.Reads);
        Assert.Contains(explanation.Events, e => e.ReplayEvent.Fault == expected);
        if (!scenario.StartsWith("bound", StringComparison.Ordinal))
            Assert.DoesNotContain(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Apply);
    }

    [Fact]
    public void SuccessfulBoundsMapRelatedSlotsAndFrozenDerivedAssignments()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, d =>
        {
            var row = d.Single(r => r["_key"]!.GetValue<int>() == 37);
            row["minAttributeID"] = 116; row["maxAttributeID"] = 117;
        });
        NativeGraphFixture.SetAttributes(files, 10, (116, 30), (117, 40));
        using var fixture = new EffectFixture(files, EffectFixture.Request(false));
        var explanation = Check(fixture, [new("module.gun2", 9000)], [new("ship", 37)]);
        Assert.Single(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.LowerApply);
        Assert.Single(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.UpperApply);
    }

    [Fact]
    public void PenaltyRanksIncludeTiesAndSeparateSignsWithActualFrozenApplications()
    {
        var files = NativeGraphFixture.Files(6, 20);
        NativeGraphFixture.Definitions(files,
            d => d.Single(r => r["_key"]!.GetValue<int>() == 37)["stackable"] = false);
        var types = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("types")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        types.Add(InstanceFixture.Type(21, 20)); InstanceFixture.Rows(files, "types", types.ToArray());
        var dogma = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("typeDogma")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        dogma.Add(InstanceFixture.Dogma(21, (114, -20))); InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        var request = EffectFixture.Request(false);
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "gun3", ["typeId"] = 21 });
        using var fixture = new EffectFixture(files, request);
        var explanation = Check(fixture,
            [new("module.gun2", 9000), new("module.gun10", 9000), new("module.gun3", 9000)], [new("ship", 37)]);
        var ranks = explanation.Events.Where(e => e.ReplayEvent.Kind == AttributeReplayKind.Penalty).ToArray();
        Assert.Equal(3, ranks.Length);
        Assert.Equal(new int?[] { 0, 0, 1 }, ranks.Select(e => e.ReplayEvent.Rank).Order());
        Assert.Contains(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Apply
            && e.ReplayEvent.Penalty < 1);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void SourceThenRankingFaultsPrecedeConflictingAssignment(bool sourceMissing)
    {
        var files = NativeGraphFixture.Files(modifiers:
        [EffectFixture.Modifier(function: "ItemModifier", operation: -1, from: 114, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", operation: 5, from: 116, target: 37)]);
        NativeGraphFixture.SetAttributes(files, 20, (114, 0.0));
        if (!sourceMissing) NativeGraphFixture.SetAttributes(files, 20, (116, 0));
        NativeGraphFixture.SetAttributes(files, 30, (114, -0.0), (116, 1));
        NativeGraphFixture.Definitions(files,
            d => d.Single(r => r["_key"]!.GetValue<int>() == 37)["stackable"] = false);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var explanation = Check(fixture, [new("module.gun2", 9000), new("charge.gun2", 9000)],
            [new("ship", 37)]);
        Assert.Equal(sourceMissing ? AttributeFault.DefaultMissing : AttributeFault.DivideByZero,
            explanation.Reads[0].Result.Fault);
        Assert.DoesNotContain(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.AssignmentCheck);
        Assert.DoesNotContain(explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Apply);
    }

    private static EveNativeQueryExplanation Check(EffectFixture fixture, EveNativeEffectSelection[] selections,
        StaticAttributeQuery[] roots) => Check(fixture, NativeGraphFixture.Query(fixture, selections, roots));

    internal static EveNativeQueryExplanation Check(EffectFixture fixture, AdmittedEveNativeQuery query)
    {
        var frozen = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, query.Selections);
        return ExplanationAssertions.Check(query, frozen.Graph, frozen.Bindings);
    }
}
