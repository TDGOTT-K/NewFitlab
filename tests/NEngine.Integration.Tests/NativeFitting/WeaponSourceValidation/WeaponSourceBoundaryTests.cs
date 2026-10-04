using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;

public sealed class WeaponSourceBoundaryTests
{
    public static IEnumerable<object[]> Faults => new[] { 51, 64, 114, 116, 117, 118 }
        .SelectMany(id => new[] { "unit", "negative" }.Select(kind => new object[] { id, kind }));
    public static IEnumerable<object[]> Missing => new[] { 51, 64, 114, 116, 117, 118 }
        .SelectMany(id => new[] { "value", "definition", "default" }.Select(kind => new object[] { id, kind }));
    public static IEnumerable<object[]> Zeros => new[] { 64, 114, 116, 117, 118 }
        .SelectMany(id => new[] { false, true }.Select(negative => new object[] { id, negative }));

    [Theory]
    [MemberData(nameof(Zeros))]
    public void Multiplier_and_damage_accept_both_zeros_without_rewriting_bits(int attribute, bool negative)
    {
        var files = WeaponSourceFixture.Create();
        var bits = negative ? long.MinValue : 0;
        WeaponSourceFixture.Value(files, attribute == 64 ? 20 : 30, attribute, BitConverter.Int64BitsToDouble(bits));
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        WeaponValidationAssertions.Owned(result, WeaponValidationAssertions.Turret);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, result.Status); Assert.Single(result.CompletedPairs);
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(result.Attempts.Single(a => a.AttributeId == attribute)
            .Raw.Value!.Value));
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(EveWeaponBaseline.Analyze(fixture.Store, 20, 30)
            .Inputs.Single(i => i.AttributeId == attribute).Value));
    }

    [Theory]
    [MemberData(nameof(Faults))]
    public void Every_source_checks_unit_before_nonnegative_and_stops_at_the_exact_field(int attribute, string kind)
    {
        var files = WeaponSourceFixture.Create();
        var position = Array.IndexOf(WeaponValidationAssertions.Turret, attribute);
        foreach (var later in WeaponValidationAssertions.Turret.Skip(position))
            WeaponSourceFixture.Value(files, later is 51 or 64 ? 20 : 30, later, -1);
        if (kind == "unit") WeaponSourceFixture.Unit(files, attribute, 115);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        var order = WeaponValidationAssertions.Turret.Take(position + 1).ToArray();
        WeaponValidationAssertions.Owned(result, order);
        Assert.Empty(result.CompletedPairs); Assert.Equal(position, result.ValidatedInputs.Count);
        Assert.Equal(kind == "unit" ? EveOrdinaryChargeFailureKind.Unit : EveOrdinaryChargeFailureKind.Value,
            result.Failure!.Category);
        Assert.Equal(attribute, result.Failure.Attempt!.AttributeId);
        Oracle(fixture, result);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Pair_group_and_turret_size_reject_before_bad_cycle(bool size)
    {
        var files = WeaponSourceFixture.Create();
        WeaponSourceFixture.Value(files, 20, size ? 128 : 604, -1);
        WeaponSourceFixture.Value(files, 20, 51, -1);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        WeaponValidationAssertions.Owned(result, size ? [604, 128] : [604]);
        Assert.Equal(size ? 128 : 604, result.Failure!.Attempt!.AttributeId);
        Assert.Empty(result.CompletedPairs); Oracle(fixture, result);
    }

    [Theory]
    [InlineData(0L, false)] [InlineData(long.MinValue, false)]
    [InlineData(1L, false)] [InlineData(500L, false)] [InlineData(501L, true)]
    [InlineData(1000L, true)] [InlineData(4607182418800017408L, true)]
    public void Cycle_checks_the_converted_value_and_retains_original_bits_and_validated_read(long bits, bool passes)
    {
        var files = WeaponSourceFixture.Create();
        WeaponSourceFixture.Value(files, 20, 51, BitConverter.Int64BitsToDouble(bits));
        // All damage is zero so the independent baseline can complete even at the smallest positive seconds.
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        WeaponValidationAssertions.Owned(result, passes ? WeaponValidationAssertions.Turret : [604, 128, 128, 51]);
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(result.Attempts[3].Raw.Value!.Value));
        Assert.Same(result.Attempts[3], result.ValidatedInputs[3]);
        Assert.Equal(passes ? 1 : 0, result.CompletedPairs.Count);
        if (passes)
        {
            Assert.Null(result.Failure);
            var baseline = EveWeaponBaseline.Analyze(fixture.Store, 20, 30);
            Assert.True(baseline.CycleSeconds > 0);
        }
        else
        {
            Assert.Equal(EveOrdinaryChargeFailureKind.Value, result.Failure!.Category);
            Assert.Equal("EVE_CYCLE", result.Failure.Code);
            Assert.Equal("Cycle must be positive.", result.Failure.Message);
            Assert.Equal(4, result.ValidatedInputs.Count); Oracle(fixture, result);
        }
    }

    [Theory]
    [MemberData(nameof(Missing))]
    public void Missing_definition_or_explicit_value_is_not_replaced_with_a_declared_default(int attribute, string kind)
    {
        var files = WeaponSourceFixture.Create();
        var type = attribute is 51 or 64 ? 20 : 30;
        WeaponSourceFixture.DropValue(files, type, attribute);
        if (kind == "definition") WeaponSourceFixture.DropDefinition(files, attribute);
        if (kind == "default")
            WeaponSourceFixture.Edit(files, "dogmaAttributes", attribute, r => r["defaultValue"] = 1);
        using var fixture = new EffectFixture(files, InstanceFixture.BasicRequest());
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        var position = Array.IndexOf(WeaponValidationAssertions.Turret, attribute);
        WeaponValidationAssertions.Owned(result, WeaponValidationAssertions.Turret.Take(position + 1).ToArray());
        Assert.Empty(result.CompletedPairs); Assert.Equal(position, result.ValidatedInputs.Count);
        Assert.Equal(EveOrdinaryChargeFailureKind.Data, result.Failure!.Category);
        Assert.Equal(kind == "definition" ? EveAttributeValueStatus.AttributeMissing
            : EveAttributeValueStatus.ValueMissing, result.Attempts[^1].Raw.Status);
        Assert.Equal(kind == "definition", result.Attempts[^1].Definition is null);
        Oracle(fixture, result);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Non_sample_missile_ignores_all_multiplier_faults_and_size_and_preserves_signed_zero_damage(bool offline)
    {
        var files = WeaponSourceFixture.Create(missile: true);
        WeaponSourceFixture.Complete(files, 20, 30, true);
        WeaponSourceFixture.Value(files, 20, 64, -1); WeaponSourceFixture.Unit(files, 64, 115);
        WeaponSourceFixture.Value(files, 20, 128, -1); WeaponSourceFixture.Unit(files, 128, 115);
        WeaponSourceFixture.Value(files, 30, 114, -0.0);
        var request = InstanceFixture.BasicRequest(); request["items"]![0]!["online"] = !offline;
        using var fixture = new EffectFixture(files, request);
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(fixture.Plan);
        WeaponValidationAssertions.Owned(result, WeaponValidationAssertions.Missile);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, result.Status);
        Assert.Equal(EveOrdinaryChargeFamily.Missile, Assert.Single(result.CompletedPairs).Family);
        Assert.Equal(!offline, result.CompletedPairs[0].Pair.Module.Online);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(result.Attempts[2].Raw.Value!.Value));
        Assert.Equal(BitConverter.DoubleToInt64Bits(EveWeaponBaseline.Analyze(fixture.Store, 20, 30)
            .Inputs.Single(i => i.AttributeId == 114).Value),
            BitConverter.DoubleToInt64Bits(result.Attempts[2].Raw.Value!.Value));
    }

    [Fact]
    public void Non_sample_turret_and_five_explicit_groups_keep_fixed_order()
    {
        var files = WeaponSourceFixture.Create();
        WeaponSourceFixture.Edit(files, "typeDogma", 20, r =>
        {
            var values = r["dogmaAttributes"]!.AsArray();
            values.Remove(values.Single(v => v!["attributeID"]!.GetValue<int>() == 604));
            foreach (var id in new[] { 610, 609, 606, 605, 604 })
                values.Add(new JsonObject { ["attributeID"] = id, ["value"] = 30 });
        });
        var plan = WeaponSourceFixture.Plan(files);
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(plan);
        WeaponValidationAssertions.Owned(result, [604, 605, 606, 609, 610, 128, 128, 51, 64, 114, 116, 117, 118]);
        Assert.Equal(EveOrdinaryChargeFamily.ConventionalTurret, Assert.Single(result.CompletedPairs).Family);
        WeaponSourceFixture.Unit(files, 610, 117);
        var bad = EveOrdinaryChargeValidation.ValidateWithWeaponSources(WeaponSourceFixture.Plan(files));
        WeaponValidationAssertions.Owned(bad, [604, 605, 606, 609, 610]);
        Assert.Equal("EVE_UNIT", bad.Failure!.Code); Assert.Empty(bad.CompletedPairs);
    }

    [Fact]
    public void No_charge_skips_even_unsupported_bad_sources_and_missing_definitions()
    {
        var files = ChargeStructureFixture.Files(moduleGroup: 512, defaults: [9000]);
        var request = InstanceFixture.BasicRequest(); request["items"]![0]!.AsObject().Remove("chargeTypeId");
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(WeaponSourceFixture.Plan(files, request));
        WeaponValidationAssertions.Owned(result);
        Assert.Equal(EveOrdinaryChargeStatus.LimitedComplete, result.Status); Assert.Empty(result.CompletedPairs);
        Assert.Empty(result.Attempts); Assert.Empty(result.ValidatedInputs);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Later_source_or_unsupported_retains_the_entire_first_pair_and_stops_all_later_modules(bool unsupported)
    {
        var files = WeaponSourceFixture.Create(); WeaponSourceFixture.Complete(files, 21, 31, false);
        WeaponSourceFixture.Value(files, 21, 51, 0);
        if (unsupported) WeaponSourceFixture.Edit(files, "typeDogma", 21, r =>
            r["dogmaEffects"]![0]!["isDefault"] = false);
        var request = InstanceFixture.BasicRequest();
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "later", ["typeId"] = 21, ["chargeTypeId"] = 31 });
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "last", ["typeId"] = 20, ["chargeTypeId"] = 30 });
        var plan = WeaponSourceFixture.Plan(files, request);
        var result = EveOrdinaryChargeValidation.ValidateWithWeaponSources(plan);
        WeaponValidationAssertions.Owned(result, unsupported ? [WeaponValidationAssertions.Turret]
            : [WeaponValidationAssertions.Turret, [604, 51]]);
        Assert.Same(plan, result.Plan); Assert.Single(result.CompletedPairs);
        Assert.Equal(1, result.Failure!.Pair.PairIndex); Assert.Equal(1, result.Failure.Pair.ModuleIndex);
        Assert.Equal(4, result.Failure.Pair.ModuleInstanceIndex);
        Assert.Equal(5, result.Failure.Pair.ChargeInstanceIndex);
        Assert.Equal(unsupported ? "ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED" : "EVE_CYCLE", result.Failure.Code);
        Assert.Equal(result.Attempts.Count, result.ValidatedInputs.Count);
        var saved = ChargeAssertions.Json(new { result.CompletedPairs, result.Attempts, result.ValidatedInputs });
        WeaponSourceFixture.Value(files, 20, 51, 0);
        var interleaved = EveOrdinaryChargeValidation.ValidateWithWeaponSources(
            WeaponSourceFixture.Plan(files, request));
        Assert.Empty(interleaved.CompletedPairs); Assert.Equal("EVE_CYCLE", interleaved.Failure!.Code);
        var repeated = EveOrdinaryChargeValidation.ValidateWithWeaponSources(plan);
        Assert.NotSame(result, repeated); Assert.Same(plan, repeated.Plan);
        Assert.NotSame(result.Attempts, repeated.Attempts);
        ChargeAssertions.Equal(saved, ChargeAssertions.Json(new
            { repeated.CompletedPairs, repeated.Attempts, repeated.ValidatedInputs }));
        ChargeAssertions.Equal(saved, ChargeAssertions.Json(new
            { result.CompletedPairs, result.Attempts, result.ValidatedInputs }));
    }

    private static void Oracle(EffectFixture fixture, EveOrdinaryChargeResult result)
    {
        var e = Assert.Throws<EngineException>(() => EveWeaponBaseline.Analyze(fixture.Store, 20, 30));
        ChargeAssertions.Failure(ChargeAssertions.Json(new { e.Code, e.Message, e.Details, e.Issues }), result);
    }
}
