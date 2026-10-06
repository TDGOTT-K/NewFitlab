namespace NEngine.Core.Data;

public sealed record EveWeaponBaseResult(int BuildNumber, string SourceSha256, int WeaponTypeId, int ChargeTypeId,
    string Mechanism, double VolleyDamage, double CycleSeconds, double NominalDps,
    Dictionary<string, double> DamageComponents, IReadOnlyList<SdeValue> Inputs,
    Dictionary<string, AttributeTrace> Formula, IReadOnlyList<int> UnappliedEffects,
    string Verification = "base_formula_reference_checked", string Scope = "bare_weapon_and_charge",
    bool CompleteFitSupported = false, string RuleVersion = EveWeaponBaseline.Version);

/// <summary>Raw weapon/charge diagnostic. No skill, hull or equipment effect is silently applied or declared covered.</summary>
public static class EveWeaponBaseline
{
    public static IReadOnlyList<int> ChargeGroupAttributeIds { get; }=Array.AsReadOnly(new[]{604,605,606,609,610});
    public const string Version = "bare-weapon-v6";
    public static EveWeaponBaseResult Analyze(SdeStore store, int weaponTypeId, int chargeTypeId)
    {
        var weapon = store.Read("types", weaponTypeId); var charge = store.Read("types", chargeTypeId);
        var weaponGroup = SdeCompiler.Integer(weapon, "groupID"); var chargeGroup = SdeCompiler.Integer(charge, "groupID");
        if (SdeCompiler.Integer(store.Read("groups", weaponGroup), "categoryID") != 7
            || SdeCompiler.Integer(store.Read("groups", chargeGroup), "categoryID") != 8)
            throw new EngineException("EVE_WEAPON_CATEGORY", "Expected a module and ammunition.");
        if(weaponGroup==4807||chargeGroup==4808)throw new EngineException("BREACHER_POD_OUTPUT_UNAVAILABLE","Breacher pod damage over time requires a dedicated target-dependent projection; ordinary missile DPS is not applicable.");
        if(weaponGroup==862)throw new EngineException("BOMB_BASELINE_UNSUPPORTED","Bombs require a dedicated source projection; ordinary missile DPS ignores reactivation and utility payloads.");
        if(weaponGroup==512||chargeGroup==88)throw new EngineException("EVE_DEFENDER_NOT_SHIP_WEAPON","Defender missiles intercept incoming bombs; they have no admitted ship-target damage formula.");
        if(weaponGroup is 481 or 589)throw new EngineException("EVE_PROBE_NOT_WEAPON","Probe deployment is not missile damage; use native fitting classification and a supported probe runtime.");
        var effects = SdeCompiler.Array(store.Read("typeDogma", weaponTypeId), "dogmaEffects").ToArray();
        var defaults = effects.Where(e => e.GetProperty("isDefault").GetBoolean()).Select(e => SdeCompiler.Integer(e, "effectID")).ToArray();
        if (defaults.Length != 1 || defaults[0] is not (10 or 34 or 101 or 6995 or 8037)||defaults[0]==10&&weaponGroup!=53||defaults[0]==6995&&weaponGroup!=1986||defaults[0]==8037&&weaponGroup!=4060)
            throw new EngineException("EVE_WEAPON_UNSUPPORTED", "Only admitted conventional, entropic cold-start, single-target Vorton and missile base formulas are available.");
        var turret = defaults[0] is 10 or 34 or 6995;var vorton=defaults[0]==8037;
        var inputs = new List<SdeValue>();
        double Read(int type, int attr, int unit)
        {
            var value = store.Attribute(type, attr);
            if (value.UnitId != unit) throw new EngineException("EVE_UNIT", $"attribute {attr} expected SDE unit {unit}.");
            if (value.Value < 0) throw new EngineException("EVE_VALUE", $"attribute {attr} must be nonnegative.");
            inputs.Add(value); return value.Value;
        }
        var explicitWeapon = store.ExplicitAttributes(weaponTypeId);
        var allowedGroups = new List<double>();
        foreach (var key in ChargeGroupAttributeIds)
            if (explicitWeapon.ContainsKey(key)) allowedGroups.Add(Read(weaponTypeId, key, 115));
        if (!allowedGroups.Contains(chargeGroup)) throw new EngineException("EVE_CHARGE_INCOMPATIBLE", "Charge group is not admitted by the module.");
        if ((turret||vorton) && Read(weaponTypeId, 128, 117) != Read(chargeTypeId, 128, 117))
            throw new EngineException("EVE_CHARGE_SIZE", "Charge size does not match the weapon.");
        var seconds = Read(weaponTypeId, 51, 101) / 1000; // SDE duration is milliseconds, not seconds.
        if (seconds <= 0) throw new EngineException("EVE_CYCLE", "Cycle must be positive.");
        var multiplier = turret||vorton ? Read(weaponTypeId, 64, 104) : (double?)null;
        var graph = new AttributeDocument { Id = "eve-bare-weapon", Verification = "base_formula_reference_checked" };
        AttributeDefinition Constant(double n, string unit) => new(unit, new() { Value = n, Unit = unit });
        Expression Ref(string key) => new() { Op = "ref", Ref = key };
        var ammo = new AttributeObject { Id = "charge", Kind = "charge" };
        var names = new[] { (114, "em"), (116, "explosive"), (117, "kinetic"), (118, "thermal") };
        foreach (var (id, name) in names) ammo.Attributes[name] = Constant(Read(chargeTypeId, id, 113), "hp");
        var sum = names.Select(n => Ref("charge/" + n.Item2)).Aggregate((left, right) => new() { Op = "sum", Args = [left, right] });
        ammo.Attributes["total"] = new("hp", sum);
        var module = new AttributeObject { Id = "weapon", Kind = "module", Attributes = new() { ["cycle"] = Constant(seconds, "s") } };
        if (multiplier is not null) module.Attributes["multiplier"] = Constant(multiplier.Value, "scalar");
        module.Attributes["volley"] = new("hp", multiplier is null ? Ref("charge/total")
            : new() { Op = "multiply", Args = [Ref("charge/total"), Ref("weapon/multiplier")] });
        module.Attributes["dps"] = new("hp/s", new() { Op = "divide", Args = [Ref("weapon/volley"), Ref("weapon/cycle")] });
        graph.Objects.AddRange([ammo, module]);
        var traces = new AttributeEvaluator(graph).EvaluateAll();
        var unapplied = effects.Concat(SdeCompiler.Array(store.Read("typeDogma", chargeTypeId), "dogmaEffects"))
            .Select(e => SdeCompiler.Integer(e, "effectID")).Distinct().Order().ToArray();
        return new(store.Manifest.Source.BuildNumber, store.Manifest.Source.Sha256, weaponTypeId, chargeTypeId,
            vorton?"vorton_single_target_baseline":defaults[0]==6995?"entropic_turret_cold_baseline":turret ? "conventional_turret_baseline" : "missile_launcher_baseline", traces["weapon/volley"].Final.Value, seconds,
            traces["weapon/dps"].Final.Value, names.ToDictionary(n => n.Item2, n => traces["charge/" + n.Item2].Final.Value * (multiplier ?? 1)),
            inputs, traces, unapplied,Scope:vorton?"bare_single_target_vorton_without_arcs_application_or_receiver_resistance":"bare_weapon_and_charge");
    }
}
