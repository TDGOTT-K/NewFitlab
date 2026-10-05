using System.Reflection;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponReloadPreconditions;

public sealed class WeaponReloadPreconditionTests
{
    [Theory]
    [InlineData(55, false)]
    [InlineData(74, false)]
    [InlineData(1986, false)] // Synthetic group rule only; default34 does not admit entropic capability.
    [InlineData(20, true)]
    [InlineData(55, true)]
    public void Explicit_types_and_dogma_sources_require_only_a_future_selector(int group, bool missile)
    {
        foreach (var dogma in new[] { false, true })
        {
            using var f = new EffectFixture(ReloadPreconditionFixture.Files(group, missile, dogma: dogma),
                InstanceFixture.BasicRequest());
            var plan = FinalWeaponFixture.Plan(f);
            var pair = Assert.Single(plan.WeaponPlan!.Pairs);
            var roots = plan.RootPlan.Roots.ToArray();
            var result = EveOrdinaryWeaponReloadPreconditions.Classify(pair);
            Check(result, pair, EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector, null);
            Assert.Equal(roots, plan.RootPlan.Roots);
            Assert.DoesNotContain(plan.RootPlan.Roots, r => r.AttributeId is 38 or 161 or 56 or 1795);
            Assert.DoesNotContain(pair.Roots, r => r.Root.AttributeId is 38 or 161 or 56 or 1795);
            Assert.Equal(dogma ? "typeDogma:20:38" : "types:20:capacity", pair.Pair.Module.Attributes[38].Origin);
            Assert.Equal(dogma ? "typeDogma:30:161" : "types:30:volume", pair.Pair.Charge.Attributes[161].Origin);
            Assert.Same(dogma ? pair.Pair.ModuleDogma!.Record : pair.Pair.ModuleTypeSource,
                pair.Pair.Module.Attributes[38].Source);
            Assert.Same(dogma ? pair.Pair.ChargeDogma!.Record : pair.Pair.ChargeTypeSource,
                pair.Pair.Charge.Attributes[161].Source);
        }
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void Missing_either_explicit_key_is_nonfatal_and_defaults_do_not_fill_it(bool missile,
        bool capacity, bool volume)
    {
        var files = ReloadPreconditionFixture.Files(missile: missile, capacity: capacity, volume: volume);
        WeaponSourceFixture.Edit(files, "dogmaAttributes", 38, r => r["defaultValue"] = 10);
        WeaponSourceFixture.Edit(files, "dogmaAttributes", 161, r => r["defaultValue"] = 1);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var pair = Assert.Single(FinalWeaponFixture.Plan(f).WeaponPlan!.Pairs);
        Assert.Equal(capacity, pair.Pair.Module.Attributes.ContainsKey(38));
        Assert.Equal(volume, pair.Pair.Charge.Attributes.ContainsKey(161));
        Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
            EveOrdinaryWeaponReloadPreconditionKind.ExplicitVolumeRequired, "EXPLICIT_VOLUME_REQUIRED");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Non_whitelisted_turret_precedes_missing_volumes(bool volumes)
    {
        using var f = new EffectFixture(ReloadPreconditionFixture.Files(20, capacity: volumes, volume: volumes),
            InstanceFixture.BasicRequest());
        var pair = Assert.Single(FinalWeaponFixture.Plan(f).WeaponPlan!.Pairs);
        Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
            EveOrdinaryWeaponReloadPreconditionKind.TurretChargeConsumptionUnverified,
            "TURRET_CHARGE_CONSUMPTION_UNVERIFIED");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Synthetic_group53_is_outside_scope_even_with_missing_volumes(bool volumes)
    {
        using var f = new EffectFixture(ReloadPreconditionFixture.Files(53, capacity: volumes, volume: volumes),
            InstanceFixture.BasicRequest());
        var pair = Assert.Single(FinalWeaponFixture.Plan(f).WeaponPlan!.Pairs);
        Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
            EveOrdinaryWeaponReloadPreconditionKind.OutsideScope, null);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Signed_zero_wrong_units_and_absent_selector_reload_definitions_do_not_change_classification(
        bool negative, bool dogma)
    {
        var zero = negative ? BitConverter.Int64BitsToDouble(long.MinValue) : 0.0;
        var files = ReloadPreconditionFixture.Files(dogma: dogma, value: zero);
        WeaponSourceFixture.Unit(files, 38, 1); WeaponSourceFixture.Unit(files, 161, 1);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        Assert.DoesNotContain(f.Plan.Definitions, d => d.Record.Id is 56 or 1795);
        var pair = Assert.Single(FinalWeaponFixture.Plan(f).WeaponPlan!.Pairs);
        Assert.Equal(BitConverter.DoubleToInt64Bits(zero),
            BitConverter.DoubleToInt64Bits(pair.Pair.Module.Attributes[38].Value));
        Assert.Equal(BitConverter.DoubleToInt64Bits(zero),
            BitConverter.DoubleToInt64Bits(pair.Pair.Charge.Attributes[161].Value));
        Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
            EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector, null);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Dogma_takes_priority_when_types_agrees_and_conflicts_still_reject(int property)
    {
        var files = ReloadPreconditionFixture.Files(dogma: true);
        WeaponSourceFixture.Edit(files, "types", 20, r => r["capacity"] = property);
        files.Seal(); var data = files.Admit();
        var admission = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(InstanceFixture.BasicRequest()), data);
        if (property == 2)
        {
            Assert.Null(admission.Plan); Assert.Equal(EveFitInstanceFailure.DataSource, admission.Error!.Category);
            Assert.Equal("/data/types/20/capacity", admission.Error.Path);
            Assert.Equal("Conflicting explicit property.", admission.Error.Detail);
            Assert.Same(data.Types.Single(t => t.Record.Id == 20).Record, admission.Error.Source);
            return;
        }
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var pair = Assert.Single(FinalWeaponFixture.Plan(f).WeaponPlan!.Pairs);
        Assert.Same(pair.Pair.ModuleDogma!.Record, pair.Pair.Module.Attributes[38].Source);
        Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
            EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector, null);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 2)]
    [InlineData(0.01, -1)]
    public void Raw_volume_capacity_and_charge_rate_values_do_not_select_or_validate_reload(double value,
        double rate)
    {
        var files = ReloadPreconditionFixture.Files(dogma: true, value: value);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        definitions.Add(InstanceFixture.Attribute(56, 1)); // Even a wrong selector unit is not read here.
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        ReloadPreconditionFixture.Value(files, 20, 56, rate);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var pair = Assert.Single(FinalWeaponFixture.Plan(f).WeaponPlan!.Pairs);
        Assert.Equal(BitConverter.DoubleToInt64Bits(rate),
            BitConverter.DoubleToInt64Bits(pair.Pair.Module.Attributes[56].Value));
        Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
            EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector, null);
    }

    [Fact]
    public void Applied_modifier_does_not_supply_an_explicit_instance_capacity()
    {
        var files = ReloadPreconditionFixture.Files(capacity: false);
        var definitions = ApplicationFixture.Rows(files, "dogmaAttributes");
        definitions.Add(InstanceFixture.Attribute(547));
        InstanceFixture.Rows(files, "dogmaAttributes", definitions.ToArray());
        ReloadPreconditionFixture.Value(files, 20, 547, 10);
        ApplicationFixture.AddEffect(files, 9000, 0, EffectFixture.Modifier(domain: "itemID", target: 38));
        WeaponSourceFixture.Edit(files, "typeDogma", 20, r => r["dogmaEffects"]!.AsArray().Add(
            new JsonObject { ["effectID"] = 9000, ["isDefault"] = false }));
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f);
        Assert.Contains(plan.Application.Plan!.Expansions.SelectMany(e => e.Edges), e => e.TargetAttribute == 38);
        var pair = Assert.Single(plan.WeaponPlan!.Pairs);
        Assert.False(pair.Pair.Module.Attributes.ContainsKey(38));
        Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
            EveOrdinaryWeaponReloadPreconditionKind.ExplicitVolumeRequired, "EXPLICIT_VOLUME_REQUIRED");
    }

    [Fact]
    public void Original_pair_order_dot_ids_and_root_plan_survive_repeated_cold_classification()
    {
        var request = InstanceFixture.BasicRequest();
        request["items"] = new JsonArray(new[] { "z.2", "a.10" }.Select((id, index) => (JsonNode?)new JsonObject
            { ["id"] = id, ["typeId"] = 20, ["chargeTypeId"] = 30, ["slotIndex"] = index }).ToArray());
        using var f = new EffectFixture(ReloadPreconditionFixture.Files(), request);
        var plan = FinalWeaponFixture.Plan(f); var rootPlan = plan.RootPlan;
        Assert.Equal(new[] { "module.z.2", "module.a.10" }, plan.WeaponPlan!.Pairs.Select(p => p.Pair.Module.Id));
        foreach (var pair in plan.WeaponPlan.Pairs)
        {
            Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
                EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector, null);
            Check(EveOrdinaryWeaponReloadPreconditions.Classify(pair), pair,
                EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector, null);
            Assert.Same(f.Plan.Instances[pair.Pair.ModuleInstanceIndex], pair.Pair.Module);
            Assert.Same(f.Plan.Instances[pair.Pair.ChargeInstanceIndex], pair.Pair.Charge);
        }
        Assert.Same(rootPlan, plan.RootPlan);
    }

    [Fact]
    public void Result_is_sealed_readonly_and_has_no_public_constructor_or_read_products()
    {
        var type = typeof(EveOrdinaryWeaponReloadPrecondition);
        Assert.True(type.IsSealed); Assert.Empty(type.GetConstructors());
        Assert.All(type.GetProperties(), p => Assert.Null(p.SetMethod));
        Assert.Equal(new[] { "CompletedPair", "Installation", "Kind", "Pair", "PairPlan", "Reason" },
            type.GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal));
        var constructor = Assert.Single(type.GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance));
        Assert.True(constructor.IsAssembly);
    }

    internal static void Check(EveOrdinaryWeaponReloadPrecondition result, EveOrdinaryWeaponPairPlan pair,
        EveOrdinaryWeaponReloadPreconditionKind kind, string? reason)
    {
        Assert.Equal(kind, result.Kind); Assert.Equal(reason, result.Reason);
        Assert.Same(pair, result.PairPlan); Assert.Same(pair.Pair, result.Pair);
        Assert.Same(pair.CompletedPair, result.CompletedPair); Assert.Same(pair.Installation, result.Installation);
    }
}
