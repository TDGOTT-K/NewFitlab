using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Effects.Selectors;

public sealed class EveDeclarativeSelectorTests
{
    [Theory]
    [InlineData("unknown", "unknown", null, "DOGMA_DOMAIN")]
    [InlineData("otherID", "unknown", null, "DOGMA_FUNCTION")]
    [InlineData("structureID", "unknown", null, "DOGMA_FUNCTION")]
    [InlineData("otherID", "LocationGroupModifier", null, "DOGMA_SELECTOR")]
    [InlineData("structureID", "LocationRequiredSkillModifier", null, "DOGMA_SELECTOR")]
    [InlineData("otherID", "OwnerRequiredSkillModifier", null, "DOGMA_SELECTOR")]
    public void ValidationPrecedesEmptyContext(string domain, string function, int? skill, string code)
    {
        using var f = new EffectFixture(EffectFixture.Control(9000,
            [EffectFixture.Modifier(domain, function, skill: skill)]), EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", 9000);
        Assert.Equal(code, result.Error!.Code); Assert.Empty(result.SemanticBindings);
    }

    [Theory]
    [InlineData("otherID", "ItemModifier", null, null)]
    [InlineData("structureID", "LocationModifier", null, null)]
    [InlineData("otherID", "LocationGroupModifier", null, 20)]
    [InlineData("structureID", "OwnerRequiredSkillModifier", 3319, null)]
    public void LegalEmptyContextIsResolvedNoTargets(string domain, string function, int? skill, int? group)
    {
        using var f = new EffectFixture(EffectFixture.Control(9000,
            [EffectFixture.Modifier(domain, function, skill: skill, group: group)]), EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", 9000);
        Assert.Equal(EveDeclarativeEffectState.ResolvedNoTargets, result.Expansion!.State);
        Assert.Empty(result.SemanticBindings);
    }

    [Theory]
    [InlineData("itemID", "ItemModifier", "module.gun2", null, null)]
    [InlineData("otherID", "ItemModifier", "charge.gun2", null, null)]
    [InlineData("shipID", "LocationModifier", "module.gun10", null, null)]
    [InlineData("shipID", "LocationGroupModifier", "module.gun10", null, 20)]
    [InlineData("shipID", "LocationRequiredSkillModifier", "module.gun10", 3319, null)]
    [InlineData("charID", "OwnerRequiredSkillModifier", "charge.gun10", 3319, null)]
    public void OrdinarySelectorsMatchFrozenWithoutOnlineOrLevelFilter(string domain, string function,
        string firstTarget, int? skill, int? group)
    {
        using var f = new EffectFixture(EffectFixture.Control(9000,
            [EffectFixture.Modifier(domain, function, target: 192, skill: skill, group: group)]),
            EffectFixture.Request());
        var result = EffectOracle.Compare(f, "module.gun2", 9000);
        Assert.Equal(firstTarget, result.Expansion!.Edges[0].TargetId);
        Assert.Empty(result.SemanticBindings);
        Assert.False(f.Plan.Instances.Single(i => i.Id == "module.gun2").Online);
        Assert.All(f.Plan.Instances.Where(i => i.CategoryId == 16),
            i => Assert.Equal(0, i.Attributes[280].Value));
    }

    [Theory]
    [InlineData("effect")] [InlineData("from")] [InlineData("target")]
    [InlineData("skill")] [InlineData("operation")]
    public void MissileRedirectionRequiresExactTuple(string changed)
    {
        var effect = changed == "effect" ? 6111 : 6110;
        var m = EffectFixture.Modifier("shipID", "LocationRequiredSkillModifier",
            operation: changed == "operation" ? 5 : 6, from: changed == "from" ? 596 : 547,
            target: changed == "target" ? 281 : 37, skill: changed == "skill" ? 3320 : 3319);
        using var f = new EffectFixture(EffectFixture.Control(effect, [m]), EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", effect);
        Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", result.Error!.Code);
        var binding = Assert.Single(result.SemanticBindings);
        Assert.Equal(EveSemanticBindingState.UnverifiedSignature, binding.BindingState);
        Assert.Equal(EveSemanticConsumerState.Unknown, binding.ConsumerState);
        Assert.Equal(EveSemanticExecutionState.NotEvaluated, binding.ExecutionState);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void ConsumerRequiresUniqueDefault101(int defaults)
    {
        var files = EffectFixture.Control(6110,
            [EffectFixture.Modifier("shipID", "LocationRequiredSkillModifier", skill: 3319)]);
        var launcher = files.Row("typeDogma", 2);
        launcher["dogmaEffects"] = defaults switch
        {
            0 => new JsonArray(),
            1 => new JsonArray(new JsonObject { ["effectID"] = 6110, ["isDefault"] = true }),
            _ => new JsonArray(new JsonObject { ["effectID"] = 101, ["isDefault"] = true },
                new JsonObject { ["effectID"] = 6110, ["isDefault"] = true }),
        };
        files.Row("typeDogma", launcher, 2);
        using var f = new EffectFixture(files, EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", 6110);
        Assert.Equal("DOGMA_PAYLOAD_CONSUMER_UNSUPPORTED", result.Error!.Code);
        var binding = Assert.Single(result.SemanticBindings);
        Assert.Equal(new[] { "charge.gun10", "charge.gun2" }, binding.TargetIds);
        Assert.Equal(EveSemanticConsumerState.UnsupportedLauncherConsumer, binding.ConsumerState);
    }

    [Theory]
    [InlineData("no-charge")] [InlineData("no-3319")] [InlineData("no-skill")]
    [InlineData("no-281")] [InlineData("no-37")]
    public void MountedPayloadRequiresSkillsAndExplicitAttributes(string missing)
    {
        var files = EffectFixture.Control(12794,
            [EffectFixture.Modifier("charID", "OwnerRequiredSkillModifier", 5, 6079, 37, 3320)]);
        var charge = files.Row("typeDogma", 3);
        var attributes = charge["dogmaAttributes"]!.AsArray();
        var remove = missing switch { "no-3319" => 182, "no-skill" => 183, "no-281" => 281, "no-37" => 37, _ => -1 };
        var field = attributes.FirstOrDefault(a => a!["attributeID"]!.GetValue<int>() == remove);
        if (field is not null) attributes.Remove(field);
        files.Row("typeDogma", charge, 3);
        using var f = new EffectFixture(files, EffectFixture.Request(missing != "no-charge"));
        var result = EffectOracle.Compare(f, "ship", 12794);
        Assert.Equal(EveDeclarativeEffectState.ResolvedNoTargets, result.Expansion!.State);
        var binding = Assert.Single(result.SemanticBindings);
        Assert.Equal(EveSemanticBindingState.ResolvedNoMountedPayload, binding.BindingState);
        Assert.Equal(EveSemanticConsumerState.ConventionalMissileAttributeConsumer, binding.ConsumerState);
        Assert.Equal(EveSemanticExecutionState.RequiresRuntimeAdmissionAndActionValidation, binding.ExecutionState);
    }

    [Fact]
    public void SignatureFailureKeepsEarlierBindingAndPublishesNoEdges()
    {
        using var f = new EffectFixture(EffectFixture.Control(6110,
            [EffectFixture.Modifier("shipID", "LocationRequiredSkillModifier", skill: 3319),
             EffectFixture.Modifier("shipID", "LocationRequiredSkillModifier", from: 596, skill: 3319)]),
            EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", 6110);
        Assert.Null(result.Expansion); Assert.Equal(1, result.Error!.ModifierIndex);
        Assert.Equal(new[] { EveSemanticBindingState.BoundPayload, EveSemanticBindingState.UnverifiedSignature },
            result.SemanticBindings.Select(b => b.BindingState));
    }

    public static IEnumerable<object[]> FrozenSignatures()
    {
        var path = Path.Combine(StaticDataFixture.Root,
            "oracle/raw/src/src/NEngine.Core/Dogma/EveSemanticPayloadSignatures.cs");
        // Only the task's authorized 1-113 window. No reflection into the whitelist or new admitted types.
        var lines = File.ReadLines(path).Take(113);
        foreach (var line in lines)
        {
            var match = Regex.Match(line, @"\((\d+),(\d+),(\d+),(\d+),(\d+)\)");
            if (!match.Success) continue;
            yield return match.Groups.Cast<Group>().Skip(1)
                .Select(g => (object)int.Parse(g.Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        }
    }

    [Fact]
    public void FrozenTupleWindowHasAll103DistinctSignatures()
    {
        var tuples = FrozenSignatures().Select(row => string.Join(",", row)).ToArray();
        Assert.Equal(103, tuples.Length); Assert.Equal(103, tuples.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [MemberData(nameof(FrozenSignatures))]
    public void EveryFrozenSignatureMatchesFullBindingAndEdges(int effect, int from, int target, int skill, int op)
    {
        var owner = effect is 12794 or 12795;
        var files = EffectFixture.Control(effect, [EffectFixture.Modifier(owner ? "charID" : "shipID",
            owner ? "OwnerRequiredSkillModifier" : "LocationRequiredSkillModifier", op, from, target, skill)]);
        var charge = InstanceFixture.Dogma(30, (182, 3319), (277, 1), (281, -0.0), (37, 1.25));
        if (skill != 3319)
        {
            charge["dogmaAttributes"]!.AsArray().Add(new JsonObject { ["attributeID"] = 183, ["value"] = skill });
            charge["dogmaAttributes"]!.AsArray().Add(new JsonObject { ["attributeID"] = 278, ["value"] = 1 });
        }
        files.Row("typeDogma", charge, 3);
        using var f = new EffectFixture(files, EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", effect);
        Assert.Equal(new[] { "charge.gun10", "charge.gun2" }, result.Expansion!.Edges.Select(e => e.TargetId));
        Assert.Equal(EveSemanticBindingState.BoundPayload, Assert.Single(result.SemanticBindings).BindingState);
    }
}
