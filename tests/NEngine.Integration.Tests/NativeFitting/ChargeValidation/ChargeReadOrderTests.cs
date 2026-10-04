using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeValidation;

public sealed class ChargeReadOrderTests
{
    [Fact]
    public void All_five_explicit_fields_use_fixed_order_even_if_storage_is_reversed_and_first_matches()
    {
        var files = ChargeStructureFixture.Files();
        ChargeControls.Edit(files, [], "typeDogma", 20, row =>
        {
            row["dogmaAttributes"] = new JsonArray(new[] { 128, 610, 609, 606, 605, 604 }
                .Select(id => (JsonNode)new JsonObject { ["attributeID"] = id, ["value"] = id == 128 ? 1 : 30 })
                .ToArray());
        });
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        // Synthetic 610 definition is confined to this independent control; original T142 still has no Plan.
        // Real baseline reaches the next (out-of-scope) cycle lookup after accepting these group/size inputs.
        var later = Assert.Throws<EngineException>(() => EveWeaponBaseline.Analyze(fixture.Store, 20, 30));
        Assert.Equal("SDE_RECORD_MISSING", later.Code); Assert.Equal("dogmaAttributes:51", later.Message);
        var result = EveOrdinaryChargeValidation.Validate(fixture.Plan);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, result.Status);
        Assert.Equal(new[] { 604, 605, 606, 609, 610, 128, 128 }, result.Attempts.Select(a => a.AttributeId));
        Assert.Equal(7, result.ValidatedInputs.Count); Assert.Single(result.CompletedPairs);
        foreach (var a in result.Attempts)
        {
            var old = fixture.Store.Attribute(a.Instance.TypeId, a.AttributeId);
            Assert.Equal(BitConverter.DoubleToInt64Bits(old.Value),
                BitConverter.DoubleToInt64Bits(a.Raw.Value!.Value));
        }
    }

    [Fact]
    public void Declared_group_default_never_substitutes_for_absent_explicit_fields()
    {
        var files = ChargeStructureFixture.Files();
        ChargeControls.Edit(files, [], "typeDogma", 20, row =>
        {
            var attrs = row["dogmaAttributes"]!.AsArray();
            attrs.Remove(attrs.Single(a => a!["attributeID"]!.GetValue<int>() == 604));
        });
        ChargeControls.Edit(files, [], "dogmaAttributes", 604, row => row["defaultValue"] = 30);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var old = Assert.Throws<EngineException>(() => EveWeaponBaseline.Analyze(fixture.Store, 20, 30));
        var result = EveOrdinaryChargeValidation.Validate(fixture.Plan);
        ChargeAssertions.Failure(ChargeAssertions.Json(new { old.Code, old.Message, old.Details, old.Issues }), result);
        Assert.Equal("EVE_CHARGE_INCOMPATIBLE", old.Code);
        Assert.Empty(result.Attempts); Assert.Empty(result.ValidatedInputs); Assert.Empty(result.CompletedPairs);
    }
}
