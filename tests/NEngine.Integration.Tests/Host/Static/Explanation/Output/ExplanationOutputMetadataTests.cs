using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Explanation.Output;

public sealed class ExplanationOutputMetadataTests
{
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void DefaultMissingUnitZeroAndDuplicateSourcesKeepOriginalMetadata(bool declaredDefault)
    {
        var files = NativeGraphFixture.Files(targetBase: false);
        NativeGraphFixture.Definitions(files, definitions =>
        {
            var row = definitions.Single(d => d["_key"]!.GetValue<int>() == 37);
            if (declaredDefault) row["defaultValue"] = -0.0;
            row["unitID"] = 0;
            definitions.Add((JsonObject)row.DeepClone());
        });
        InstanceFixture.Rows(files, "dogmaUnits", new JsonObject { ["_key"] = 0, ["name"] = "Identity zero" },
            new JsonObject { ["_key"] = 1, ["name"] = "Meter" });
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(files, request);
        var result = OutputControl.Check(fixture, request, [new("module.gun2", 9000)], [new("ship", 37)]);
        var slot = Assert.Single(result.Explanation!.Slots, s => s.Key.Attribute == 37);
        Assert.Null(slot.ExplicitValue); Assert.Equal(0, slot.Unit!.Record.Id);
        Assert.Equal(2, slot.Definition.Record.Sources.Count);
        Assert.NotEqual(slot.Definition.Record.Sources[0].Line, slot.Definition.Record.Sources[1].Line);
        Assert.Same(declaredDefault ? slot.Definition.Record : null, slot.BaseSource);
        Assert.Equal(declaredDefault ? "declared_dogma_default" : null, slot.Origin);
        Assert.Equal(declaredDefault ? AttributeFault.None : AttributeFault.DefaultMissing, slot.ReplaySlot.Fault);
    }

    [Fact]
    public void EmptyCompiledRootsAndAllowedDefaultsRetainStatusesAndSignedZero()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, d => d.Single(r => r["_key"]!.GetValue<int>() == 116)
            ["defaultValue"] = -0.0);
        NativeGraphFixture.SetAttributes(files, 10, (118, 0.0));
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(files, request);
        var empty = OutputControl.Check(fixture, request, [],
            [new("ship", 116), new("ship", 117), new("missing", 37), new("ship", 99999)]).Explanation!;
        Assert.Empty(empty.Events); Assert.Empty(empty.Slots); Assert.Empty(empty.Reads);
        Assert.Equal(new[] { NEngine.Admission.Static.StaticQueryStatus.DefaultNotAllowed,
            NEngine.Admission.Static.StaticQueryStatus.MissingValue,
            NEngine.Admission.Static.StaticQueryStatus.UnknownItem,
            NEngine.Admission.Static.StaticQueryStatus.UnknownAttribute },
            empty.Evaluation.Results.Select(r => r.Status));
        var allowed = OutputControl.Check(fixture, request, [],
            [new("ship", 116, true), new("ship", 114), new("ship", 118)]).Explanation!;
        Assert.Equal(long.MinValue, allowed.Reads[0].Result.ValueBits);
        Assert.Equal(long.MinValue, allowed.Reads[1].Result.ValueBits);
        Assert.Equal(0L, allowed.Reads[2].Result.ValueBits);
    }

    [Fact]
    public void SuccessfulBoundsKeepRelatedKeysAndFrozenDerivedApplySteps()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, d =>
        {
            var row = d.Single(r => r["_key"]!.GetValue<int>() == 37);
            row["minAttributeID"] = 116; row["maxAttributeID"] = 117;
        });
        NativeGraphFixture.SetAttributes(files, 10, (116, 30), (117, 40));
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(files, request);
        var result = OutputControl.Check(fixture, request, [new("module.gun2", 9000)], [new("ship", 37)]);
        foreach (var kind in new[] { AttributeReplayKind.LowerApply, AttributeReplayKind.UpperApply })
        {
            var action = Assert.Single(result.Explanation!.Events, e => e.ReplayEvent.Kind == kind);
            Assert.NotNull(action.RelatedKey); Assert.Null(action.Modifier);
        }
    }

    [Fact]
    public void PenaltyRanksKeepTiesSeparateSignsAndOriginalModifiers()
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
        var result = OutputControl.Check(fixture, request,
            [new("module.gun2", 9000), new("module.gun10", 9000), new("module.gun3", 9000)], [new("ship", 37)]);
        Assert.Equal(new int?[] { 0, 0, 1 }, result.Explanation!.Events
            .Where(e => e.ReplayEvent.Kind == AttributeReplayKind.Penalty).Select(e => e.ReplayEvent.Rank).Order());
        Assert.Contains(result.Explanation.Events, e => e.ReplayEvent.Kind == AttributeReplayKind.Apply
            && e.ReplayEvent.Penalty < 1);
    }

    [Fact]
    public void DependencyModifierAbsentFromQueryResultsIsStillFullyProjected()
    {
        var files = NativeGraphFixture.Files(modifiers:
        [EffectFixture.Modifier(function: "ItemModifier", operation: 2, from: 114, target: 37),
            EffectFixture.Modifier(function: "ItemModifier", operation: 2, from: 37, target: 116)]);
        NativeGraphFixture.SetAttributes(files, 10, (116, 20));
        var request = EffectFixture.Request(false);
        using var fixture = new EffectFixture(files, request);
        var result = OutputControl.Check(fixture, request, [new("ship", 9000)], [new("ship", 116)]);
        var action = Assert.Single(result.Explanation!.Events, e => e.Key.Attribute == 37
            && e.ReplayEvent.Kind == AttributeReplayKind.Apply);
        Assert.NotNull(action.Modifier);
        Assert.DoesNotContain(result.Explanation.Evaluation.Results.SelectMany(r => r.Modifiers),
            m => ReferenceEquals(m, action.Modifier));
    }
}
