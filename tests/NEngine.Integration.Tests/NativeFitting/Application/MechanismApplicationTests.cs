using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public sealed class MechanismApplicationTests
{
    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void OperationsOnDifferentTypesAndSourcesUseTheSameMechanism(int operation)
    {
        var files = ApplicationFixture.Files(modifiers: [EffectFixture.Modifier(operation: operation)]);
        var types = ApplicationFixture.Rows(files, "types");
        types.Add(InstanceFixture.Type(21, 20));
        InstanceFixture.Rows(files, "types", types.ToArray());
        ApplicationFixture.SetEffects(files, 21, (9000, true));
        var request = ApplicationFixture.Request();
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "second", ["typeId"] = 21 });
        using var fixture = new EffectFixture(files, request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error); Assert.True(result.Succeeded);
        Assert.Equal(new[] { 20, 21 }, ApplicationFixture.OrdinaryCoverage(result).Select(c => c.TypeId));
        Assert.Equal(new[] { "module.a", "module.second" },
            ApplicationFixture.Declarations(result.Plan!).Select(e => e.SourceId));
        foreach (var expansion in ApplicationFixture.Declarations(result.Plan!)) Compare(fixture, expansion);
    }

    [Theory]
    [InlineData("itemID", "ItemModifier", null, null)]
    [InlineData("shipID", "LocationModifier", null, null)]
    [InlineData("shipID", "LocationGroupModifier", null, 20)]
    [InlineData("shipID", "LocationRequiredSkillModifier", 3319, null)]
    [InlineData("charID", "OwnerRequiredSkillModifier", 3319, null)]
    [InlineData("otherID", "ItemModifier", null, null)]
    [InlineData("structureID", "ItemModifier", null, null)]
    public void SelectorsKeepFrozenTargetAndEdgeOrder(string domain, string function, int? skill, int? group)
    {
        var files = ApplicationFixture.Files(modifiers:
            [EffectFixture.Modifier(domain, function, target: 192, skill: skill, group: group)]);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.True(result.Succeeded); Assert.Null(result.Error);
        Assert.Equal(new[] { "module.gun2", "module.gun10" },
            ApplicationFixture.OrdinaryCoverage(result).Select(c => c.SourceId));
        foreach (var expansion in ApplicationFixture.Declarations(result.Plan!)) Compare(fixture, expansion);
        Assert.All(ApplicationFixture.OrdinaryCoverage(result), c => Assert.Equal(domain == "structureID"
            ? EveOrdinaryEffectState.ResolvedNoTargets : EveOrdinaryEffectState.AppliedStatic, c.State));
    }

    [Theory]
    [InlineData("operation", "DOGMA_OPERATION")]
    [InlineData("domain", "DOGMA_DOMAIN")]
    [InlineData("func", "DOGMA_FUNCTION")]
    public void UnknownMechanismsDelegateExactDeclarationFailure(string field, string code)
    {
        var modifier = EffectFixture.Modifier();
        modifier[field] = field == "operation" ? JsonValue.Create(257) : JsonValue.Create("unknown");
        using var fixture = new EffectFixture(ApplicationFixture.Files(modifiers: [modifier]),
            ApplicationFixture.Request());
        var expected = EffectOracle.Compare(fixture, "module.a", 9000);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.False(result.Succeeded); Assert.Null(result.Plan);
        Assert.Equal(code, result.Error!.Code); Assert.Equal(expected.Error, result.Error.Declaration);
        Assert.Same(result.Error, Assert.Single(ApplicationFixture.OrdinaryCoverage(result)).Error);
    }

    [Fact]
    public void LaterFailureKeepsOrderedSemanticDiagnosticsButPublishesNoPlan()
    {
        var files = ApplicationFixture.Files(6110, modifiers:
            [EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319)]);
        ApplicationFixture.AddEffect(files, 9001, 0,
            EffectFixture.Modifier(),
            EffectFixture.Modifier(operation: 257));
        ApplicationFixture.AddEffect(files, 9002, 0, EffectFixture.Modifier());
        // Keep the launcher default required by the frozen semantic consumer.
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        effects.Single(e => e["_key"]!.GetValue<int>() == 101)["effectCategoryID"] = 1;
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        ApplicationFixture.SetEffects(files, 20, (101, true), (6110, false), (9001, false), (9002, false));
        using var fixture = new EffectFixture(files, ApplicationFixture.Request());
        var expected = EffectOracle.Compare(fixture, "module.a", 6110);
        var failed = EffectOracle.Compare(fixture, "module.a", 9001);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.False(result.Succeeded);
        Assert.Equal(new[] { 101, 6110, 9001, 9002 },
            ApplicationFixture.OrdinaryCoverage(result).Select(c => c.EffectId));
        Assert.Equal(2, result.Error!.CoverageIndex);
        Assert.Equal(failed.Error, result.Error.Declaration);
        Assert.Equal(1, result.Error.Declaration!.ModifierIndex);
        Assert.Single(result.SemanticBindings);
        AssertBinding(expected.SemanticBindings[0], result.SemanticBindings[0]);
        Assert.Equal(EveOrdinaryEffectState.AppliedStatic, result.Coverage[3].State);
    }

    [Fact]
    public void EmptyAdapterIsNotNoTargetsAndIdentityPrecedesDispatch()
    {
        using var fixture = new EffectFixture(ApplicationFixture.Files(modifiers: []), ApplicationFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("IMPERATIVE_EFFECT_ADAPTER_MISSING", result.Error!.Code);
        var different = ApplicationFixture.Files(9001); different.Seal();
        var mismatch = EveOrdinaryEffectApplication.Compile(fixture.Plan, different.Admit());
        Assert.Equal(EveOrdinaryEffectFailure.DataBinding, mismatch.Error!.Category);
        Assert.Null(mismatch.Plan); Assert.Empty(mismatch.Coverage); Assert.Empty(mismatch.SemanticBindings);
    }

    internal static void Compare(EffectFixture fixture, EveDeclarativeEffectPlan expansion)
    {
        var expected = EffectOracle.Compare(fixture, expansion.SourceId, expansion.EffectId).Expansion!;
        Assert.Equal(expected.Edges, expansion.Edges);
        Assert.Same(expected.EffectSource, expansion.EffectSource);
        Assert.Equal(expected.State, expansion.State);
        Assert.Equal(expected.SemanticBindings.Count, expansion.SemanticBindings.Count);
        for (var i = 0; i < expected.SemanticBindings.Count; i++)
            AssertBinding(expected.SemanticBindings[i], expansion.SemanticBindings[i]);
    }

    internal static void AssertBinding(EveDeclarativeSemanticBinding expected, EveDeclarativeSemanticBinding actual)
    {
        Assert.Equal(expected with { TargetIds = actual.TargetIds }, actual);
        Assert.Equal(expected.TargetIds, actual.TargetIds);
    }
}
