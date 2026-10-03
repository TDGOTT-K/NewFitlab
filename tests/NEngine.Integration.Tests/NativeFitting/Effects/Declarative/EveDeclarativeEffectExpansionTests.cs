using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Effects.Declarative;

public sealed class EveDeclarativeEffectExpansionTests
{
    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void OperationsAndOrdinalTargetsMatchFrozen(int operation)
    {
        using var f = new EffectFixture(EffectFixture.Control(2302,
            [EffectFixture.Modifier("otherID", "ItemModifier"),
             EffectFixture.Modifier(operation: operation), EffectFixture.Modifier("itemID", "ItemModifier")]),
            EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", 2302);
        Assert.Equal(new[] { "module.gun10", "module.gun2", "ship" }, result.Expansion!.Edges.Select(e => e.TargetId));
        Assert.Equal(new[] { "ship.2302.1.module.gun10", "ship.2302.1.module.gun2", "ship.2302.2.ship" },
            result.Expansion.Edges.Select(e => e.Id));
        Assert.All(result.Expansion.Edges, e => Assert.Equal("damage_control", e.PenaltyGroup));
    }

    [Theory]
    [InlineData("module.gun2", 0, true)] [InlineData("module.gun2", 5, false)]
    [InlineData("ship", 0, false)] [InlineData("charge.gun2", 0, false)]
    public void PenaltyEligibilityMatchesFrozen(string source, int category, bool penalty)
    {
        using var f = new EffectFixture(EffectFixture.Control(9000,
            [EffectFixture.Modifier("itemID", "ItemModifier")], category), EffectFixture.Request());
        var result = EffectOracle.Compare(f, source, 9000);
        Assert.Equal(penalty, Assert.Single(result.Expansion!.Edges).PenaltyEligible);
        Assert.Equal("default", result.Expansion.Edges[0].PenaltyGroup);
    }

    [Theory]
    [InlineData(null)] [InlineData(9)] [InlineData(257)] [InlineData(-2)]
    public void OperationFailurePrecedesBadDomainAndFunction(int? operation)
    {
        using var f = new EffectFixture(EffectFixture.Control(9000,
            [EffectFixture.Modifier("unknown", "unknown", operation)]), EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", 9000);
        Assert.Equal(EveDeclarativeFailure.Operation, result.Error!.Category);
        Assert.Equal("DOGMA_OPERATION", result.Error.Code);
        Assert.EndsWith("/modifierInfo/0/operation", result.Error.Path, StringComparison.Ordinal);
        Assert.Empty(result.SemanticBindings);
    }

    [Fact]
    public void EmptyModifierInfoRequiresAdapter()
    {
        using var f = new EffectFixture(EffectFixture.Control(9000, []), EffectFixture.Request());
        var result = EffectOracle.Compare(f, "ship", 9000);
        Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, result.Expansion!.State);
        Assert.Empty(result.Expansion.Edges); Assert.Empty(result.SemanticBindings);
        Assert.Equal(EveEffectStatus.Unverified, f.Data.Effects.Single(e => e.Record.Id == 9000).Status);
        Assert.Equal(EveFitPendingStatus.Pending, f.Plan.Effects);
    }

    [Theory]
    [InlineData("modifyingAttributeID")] [InlineData("modifiedAttributeID")]
    public void MissingRequiredAttributeRetainsSourcePosition(string field)
    {
        var m = EffectFixture.Modifier("unknown", "unknown"); m.Remove(field);
        using var f = new EffectFixture(EffectFixture.Control(9000, [m]), EffectFixture.Request());
        var result = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "ship", 9000);
        Assert.Null(result.Expansion); Assert.Empty(result.SemanticBindings);
        Assert.Equal(EveDeclarativeFailure.Declaration, result.Error!.Category);
        Assert.Equal("DOGMA_DECLARATION", result.Error.Code); Assert.Equal(0, result.Error.ModifierIndex);
        Assert.EndsWith("/modifierInfo/0/" + field, result.Error.Path, StringComparison.Ordinal);
        var source = Assert.Single(result.Error.Source!.Sources);
        Assert.StartsWith(source.File.Path + ":" + source.Line, result.Error.Path, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("domain", false)] [InlineData("func", false)]
    [InlineData("operation", true)] [InlineData("modifiedAttributeID", true)]
    [InlineData("modifyingAttributeID", true)] [InlineData("skillTypeID", true)] [InlineData("groupID", true)]
    public void StaticBoundaryRejectsMissingTextAndIntegerOverflowWithPosition(string field, bool overflow)
    {
        var m = EffectFixture.Modifier();
        if (overflow) m[field] = (long)int.MaxValue + 1;
        else m.Remove(field);
        var files = EffectFixture.Control(9000, [m]); files.Seal();
        var result = files.Compile();
        Assert.Null(result.Data); Assert.Equal(EveStaticDataFailure.Schema, result.Error!.Category);
        Assert.Equal(StaticDataFixture.MainPath("dogmaEffects"), result.Error.Path);
        Assert.Equal(2, result.Error.Line); Assert.Equal(9000, result.Error.Id);
        Assert.Equal("modifierInfo[0]." + field, result.Error.Field);
    }

    [Fact]
    public void SingleEffectFailureIsAtomicAndKeepsDiagnosticPrefix()
    {
        using var f = new EffectFixture(EffectFixture.Control(6110,
            [EffectFixture.Modifier("shipID", "LocationRequiredSkillModifier", skill: 3319),
             EffectFixture.Modifier(operation: 257)]), EffectFixture.Request());
        var result = EffectOracle.Compare(f, "module.gun2", 6110);
        Assert.Null(result.Expansion); Assert.Equal(1, result.Error!.ModifierIndex);
        Assert.Equal("DOGMA_OPERATION", result.Error.Code);
        Assert.Equal(EveSemanticBindingState.BoundPayload, Assert.Single(result.SemanticBindings).BindingState);
        Assert.Equal(new[] { "charge.gun10", "charge.gun2" }, result.SemanticBindings[0].TargetIds);
    }

    [Fact]
    public void BindingPrecedesExternalSelectionsAndEquivalentIdentityIsAccepted()
    {
        var files = EffectFixture.Control(9000, [EffectFixture.Modifier()]);
        using var f = new EffectFixture(files, EffectFixture.Request());
        var copy = files.Admit(); Assert.NotSame(f.Data, copy);
        var equal = EveDeclarativeEffectExpansion.Compile(f.Plan, copy, "ship", 9000);
        Assert.True(equal.Succeeded); Assert.Equal(f.Plan.Binding, equal.Expansion!.Binding);
        var changed = files.Row("types"); changed["name"]!["en"] = "different";
        files.Row("types", changed); files.Seal();
        var mismatch = EveDeclarativeEffectExpansion.Compile(f.Plan, files.Admit(), "missing", -1);
        Assert.Equal(EveDeclarativeFailure.DataBinding, mismatch.Error!.Category);
        Assert.Null(mismatch.Expansion); Assert.Empty(mismatch.SemanticBindings);
        var source = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "missing", -1);
        Assert.Equal(EveDeclarativeFailure.Source, source.Error!.Category);
        var effect = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "ship", -1);
        Assert.Equal(EveDeclarativeFailure.Effect, effect.Error!.Category);
        // No installation/applicability check: source need not declare this effect.
        Assert.True(EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "pilot", 9000).Succeeded);
    }

    [Fact]
    public void ResultAndInputsKeepReadOnlyOwnershipAndAllIdentities()
    {
        using var f = new EffectFixture(EffectFixture.Control(6110,
            [EffectFixture.Modifier("shipID", "LocationRequiredSkillModifier", skill: 3319)]), EffectFixture.Request());
        var before = f.Plan.Instances.Select(i => i.Attributes.Select(v =>
            (i.Id, v.Key, BitConverter.DoubleToInt64Bits(v.Value.Value), v.Value.Origin)).ToArray()).ToArray();
        var result = EffectOracle.Compare(f, "ship", 6110);
        var edges = Assert.IsAssignableFrom<IList<EveDeclarativeEdge>>(result.Expansion!.Edges);
        Assert.True(edges.IsReadOnly); Assert.Throws<NotSupportedException>(() => edges.Clear());
        var bindings = Assert.IsAssignableFrom<IList<EveDeclarativeSemanticBinding>>(result.SemanticBindings);
        Assert.True(bindings.IsReadOnly); Assert.Throws<NotSupportedException>(() => bindings.Clear());
        var targets = Assert.IsAssignableFrom<IList<string>>(bindings[0].TargetIds);
        Assert.True(targets.IsReadOnly); Assert.Throws<NotSupportedException>(() => targets[0] = "changed");
        foreach (var bytes in f.Files.Content.Values) Array.Fill(bytes, (byte)0);
        Assert.Equal(result.Expansion.Edges, EffectOracle.Compare(f, "ship", 6110).Expansion!.Edges);
        for (var i = 0; i < f.Plan.Instances.Count; i++)
            Assert.Equal(before[i], f.Plan.Instances[i].Attributes.Select(v =>
                (f.Plan.Instances[i].Id, v.Key, BitConverter.DoubleToInt64Bits(v.Value.Value), v.Value.Origin)));
        Assert.All(f.Data.Effects, e => Assert.Equal(EveEffectStatus.Unverified, e.Status));
        Assert.Equal(EveFitPendingStatus.Pending, f.Plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, f.Plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, f.Plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, f.Plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, f.Plan.Resources);
    }

    [Theory]
    [InlineData("rifter-example-skills")] [InlineData("caracal-heavy-example-skills")]
    public void SealedRealPlanEffectsExecuteFrozenComparison(string name)
    {
        var original = new InstanceFixture();
        var request = JsonNode.Parse(original.Request(name))!.AsObject();
        using var f = new EffectFixture(new StaticDataFixture(), request);
        var checkedEffects = 0;
        var checkedEdges = 0;
        var checkedBindings = 0;
        foreach (var item in f.Plan.Instances)
        {
            var dogma = f.Data.TypeDogma.FirstOrDefault(d => d.Record.Id == item.TypeId);
            if (dogma is null) continue;
            foreach (var declaration in dogma.Effects)
            {
                var effect = f.Data.Effects.Single(e => e.Record.Id == declaration.EffectId);
                // Non-declarative adapters are a distinct classification, exercised above.
                if (effect.Modifiers.Count == 0) continue;
                var compared = EffectOracle.Compare(f, item.Id, declaration.EffectId);
                checkedEffects++; checkedEdges += compared.Expansion?.Edges.Count ?? 0;
                checkedBindings += compared.SemanticBindings.Count;
            }
        }
        Assert.True(checkedEffects > 0); Assert.True(checkedEdges > 0);
        // These sealed plans have no reviewed missile tuple among their declared effects.
        // Keep the frozen empty diagnostic result exact; nonempty bindings are exercised for all reviewed tuples.
        Assert.Equal(0, checkedBindings);
    }
}
