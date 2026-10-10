using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

/// <summary>Case and reference files, formats per cases/README.md.</summary>
internal sealed record Case(string Id, string Eft, IReadOnlyDictionary<string, string> States,
    IReadOnlyDictionary<string, int> DroneActive);

internal sealed record Reference(string Source, Dictionary<string, Dictionary<int, double>> Items,
    Dictionary<string, double> Stats, HashSet<(int Type, int Attribute)> DataMismatch);

/// <summary>Conditional reference gaps for sensor stacking, NOS cost, capital travel and capital agility.
/// Only the conflicting values are excluded; raw captures and downstream comparisons are retained.</summary>
internal sealed partial record ReferenceExclusions(HashSet<ItemAttribute> Attributes, HashSet<string> Stats)
{
    private const int CloakPenaltyEffect = 854;
    private const int ScanResolution = 564;
    private const int CloakingSkill = 11579;
    private const int Cpu = 50;

    public static ReferenceExclusions For(string source, CompiledFit fit, StaticData data)
    {
        var attributes = new HashSet<ItemAttribute>();
        var stats = new HashSet<string>(StringComparer.Ordinal);
        if (source == "legacy") ExcludeDisconnectedMiningYield(fit, data, attributes);
        if (source == "pyfa")
        {
            ExcludeCapitalAgilityRepresentation(fit, data, attributes);
            ExcludeUnmodeledCapitalTravel(fit, data, attributes);
            ExcludeCloakCpuRepresentation(fit, data, attributes);
            ExcludeIndustrialCoreConsumption(fit, data, attributes);
            ExcludeIntegratedAnalyzerStrength(fit, data, attributes);
            ExcludeUnmodeledPanicDuration(fit, data, attributes);
            // 自动判定 #153: Pyfa's active NOS capacitorNeed is assumed transfer credit.
            // Keep the raw reference; judge literal fitted activation cost against legacy/SDE.
            // No other source parameter, capacitor statistic or downstream target is excluded.
            foreach (var item in fit.Items)
            {
                if (item.Kind != ItemKind.Module || item.State < ModuleState.Active) continue;
                foreach (var effect in data.TypeEffects(data.Type(item.TypeId)))
                    if (effect.EffectId == 6197 && effect.IsDefault)
                        attributes.Add(new(item.Index, 6));
            }
            foreach (var cloak in fit.Edges)
            {
                if (cloak.EffectId != CloakPenaltyEffect || cloak.Operation != ModifierOperation.PostMultiply
                    || cloak.Target.Attribute != ScanResolution
                    || fit.Items[cloak.Target.Item].Kind != ItemKind.Hull) continue;
                // Compiled edges contain only admitted, enabled effects. Match the same target, not a case ID
                // or a specific second effect: any other PostMul on this hull's scan resolution conflicts.
                if (!fit.Edges.Any(other => other.EffectId != CloakPenaltyEffect
                    && other.Operation == ModifierOperation.PostMultiply && other.Target == cloak.Target)) continue;
                attributes.Add(cloak.Target);
                stats.Add("lock.scanres");
            }
        }
        return new(attributes, stats);
    }

    /// <summary>自动判定 #251: frozen legacy captures the SDE cloak CPU reduction that Pyfa's retained
    /// values miss. Exclude only the affected Pyfa module CPU; aggregate selection is paired below.</summary>
    private static void ExcludeCloakCpuRepresentation(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        foreach (var module in CloakCpuModules(fit, data))
            attributes.Add(new(module.Index, Cpu));
    }

    /// <summary>Automatic decision #267: Pyfa's 3267 handler filters the obsolete skill 58956,
    /// not the SDE Capital Industrial Reconfiguration 28585 channel. Adopt only this target from legacy.
    /// Passive enablement is independent of core state; compiler edges and observed values cannot select
    /// the policy. An absent legacy value stays a counted gap, never a fabricated fuel quantity.</summary>
    private static void ExcludeIndustrialCoreConsumption(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int Effect = 3267, Source = 1239, Target = 714, Skill = 28585;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        foreach (var typeEffect in data.TypeEffects(data.Type(hull.TypeId)))
        {
            if (typeEffect.EffectId != Effect) continue;
            var effect = data.Effect(Effect);
            if (effect.Category != EffectCategory.Passive) continue;
            foreach (var modifier in data.Modifiers(effect))
            {
                if (modifier.Func != ModifierFunc.LocationRequiredSkillModifier
                    || modifier.Domain != ModifierDomain.Ship
                    || modifier.Operation != (int)ModifierOperation.PostPercent
                    || modifier.ModifyingAttributeId != Source || modifier.ModifiedAttributeId != Target
                    || modifier.Filter != Skill) continue;
                foreach (var module in fit.Items)
                {
                    if (module.Kind != ItemKind.Module || !module.Skills.Contains(Skill)) continue;
                    // Only 714 is omitted. Core activation, ship gate status, skill reduction sources,
                    // other module attributes and all derived statistics keep their existing comparison.
                    attributes.Add(new(module.Index, Target));
                }
            }
        }
    }

    /// <summary>Returns the admitted cloak modules reached by one of the three SDE hull bonuses.</summary>
    internal static IReadOnlyList<FitItem> CloakCpuModules(CompiledFit fit, StaticData data)
    {
        var modules = new List<FitItem>();
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        if (!HasCloakBonus(hull, data)) return modules;
        foreach (var module in fit.Items)
            if (module.Kind == ItemKind.Module && module.Skills.Contains(CloakingSkill)) modules.Add(module);
        return modules;
    }

    /// <summary>Chooses Pyfa's aggregate gap only for a paired capture whose total delta is exactly the
    /// affected online cloak CPU delta. A missing legacy aggregate remains a gap; a lone Pyfa reference does not
    /// establish the policy.</summary>
    internal static bool SelectCloakCpuAggregate(CompiledFit fit, StaticData data,
        IReadOnlyList<(string Source, Reference Ref, Quirks Q)> refs, Tolerance tolerance)
    {
        var pyfa = refs.SingleOrDefault(r => r.Source == "pyfa").Ref;
        var legacy = refs.SingleOrDefault(r => r.Source == "legacy").Ref;
        if (pyfa is null || legacy is null) return false;
        if (!pyfa.Stats.TryGetValue("cpu.used", out var pyfaTotal)) return false;
        var modules = CloakCpuModules(fit, data).Where(m => m.State >= ModuleState.Online).ToArray();
        if (modules.Length == 0) return false;
        if (!legacy.Stats.ContainsKey("cpu.used")) return true;
        var delta = 0.0;
        foreach (var module in modules)
        {
            if (!pyfa.Items.TryGetValue(module.Path!, out var pyfaValues)
                || !pyfaValues.TryGetValue(Cpu, out var pyfaCpu)) return false;
            if (!legacy.Items.TryGetValue(module.Path!, out var legacyValues)
                || !legacyValues.TryGetValue(Cpu, out var legacyCpu)) return true;
            delta += pyfaCpu - legacyCpu;
        }
        var legacyTotal = legacy.Stats["cpu.used"];
        return !tolerance.Close("cpu.used", pyfaTotal, legacyTotal)
            && tolerance.Close("cpu.used", pyfaTotal - legacyTotal, delta);
    }

    private static bool HasCloakBonus(FitItem hull, StaticData data)
    {
        return HasPassiveRequiredSkillModifier(hull, 5259, 962, Cpu, CloakingSkill, data)
            || HasPassiveRequiredSkillModifier(hull, 5260, 569, Cpu, CloakingSkill, data)
            || HasPassiveRequiredSkillModifier(hull, 5266, 1361, Cpu, CloakingSkill, data);
    }

    private static bool HasPassiveRequiredSkillModifier(FitItem item, int effectId, int source, int target,
        int skill, StaticData data)
    {
        foreach (var typeEffect in data.TypeEffects(data.Type(item.TypeId)))
        {
            if (typeEffect.EffectId != effectId) continue;
            var effect = data.Effect(effectId);
            if (effect.Category != EffectCategory.Passive) continue;
            foreach (var modifier in data.Modifiers(effect))
            {
                if (modifier.Func == ModifierFunc.LocationRequiredSkillModifier
                    && modifier.Domain == ModifierDomain.Ship
                    && modifier.Operation == (int)ModifierOperation.PostPercent
                    && modifier.ModifiedAttributeId == target && modifier.ModifyingAttributeId == source
                    && modifier.Filter == skill)
                    return true;
            }
        }
        return false;
    }

    /// <summary>自动判定 #237: Pyfa applies Capital Ships directly to agility70 and leaves carrier874 at base.
    /// Adopt the genuine legacy carrier only for the matching admitted 1616 -> 874 -> 1617 -> 70 chain.
    /// Match pinned SDE and admitted items independently of compiled edges: a broken edge must still fail
    /// against legacy, not restore a dispute. Do not taint downstream agility, align or skill source values.
    /// If legacy lacks the value, the omitted Pyfa carrier remains a counted gap, never a synthetic answer.</summary>
    private static void ExcludeCapitalAgilityRepresentation(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int CapitalShips = 20533;
        const int SkillEffect = 1616, HullEffect = 1617;
        const int AgilityBonus = 151, Carrier = 874, Agility = 70;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        if (!hull.Skills.Contains(CapitalShips))
            return;
        if (!HasPassiveShipModifier(hull, HullEffect, Carrier, Agility, ModifierOperation.PreMultiply, data))
            return;
        foreach (var skill in fit.Items)
        {
            if (skill.Kind != ItemKind.Skill || skill.TypeId != CapitalShips || skill.SkillLevel <= 0) continue;
            if (!HasPassiveShipModifier(skill, SkillEffect, AgilityBonus, Carrier,
                ModifierOperation.PostPercent, data)) continue;
            attributes.Add(new(hull.Index, Carrier));
            return;
        }
    }

    /// <summary>Identifies the approved declarative channel on its actual admitted source type.
    /// Type membership, passive enablement, domain, operation and both attribute IDs define the scope;
    /// neither observed reference/engine values nor compiler edge presence can select the policy.</summary>
    private static bool HasPassiveShipModifier(FitItem item, int effectId, int source, int target,
        ModifierOperation operation, StaticData data)
    {
        foreach (var typeEffect in data.TypeEffects(data.Type(item.TypeId)))
        {
            if (typeEffect.EffectId != effectId) continue;
            var effect = data.Effect(effectId);
            if (effect.Category != EffectCategory.Passive) continue;
            foreach (var modifier in data.Modifiers(effect))
            {
                if (modifier.Func == ModifierFunc.ItemModifier && modifier.Domain == ModifierDomain.Ship
                    && modifier.Operation == (int)operation && modifier.ModifyingAttributeId == source
                    && modifier.ModifiedAttributeId == target)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>自动判定 #217: legacy implements two explicit SDE self-status additions omitted by Pyfa.
    /// Keep raw captures and judge these targets against legacy. Match admitted modules and pinned SDE, so a
    /// missing or miscompiled edge cannot turn a wrong engine value into a reference dispute (#222). An
    /// inactive module, another effect writing the same attribute, and every other capital attribute
    /// retain their ordinary comparison. This does not implement runtime warp or gate admission.</summary>
    private static void ExcludeUnmodeledCapitalTravel(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int NetworkedSensorArray = 6567;
        const int Triage = 6581;
        const int WarpStatus = 104, WarpStrength = 105;
        const int GateStatus = 1973, GateStrength = 1974;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        foreach (var module in fit.Items)
        {
            if (module.Kind != ItemKind.Module || module.State < ModuleState.Active) continue;
            foreach (var typeEffect in data.TypeEffects(data.Type(module.TypeId)))
            {
                var (target, source) = typeEffect.EffectId switch
                {
                    NetworkedSensorArray => (WarpStatus, WarpStrength),
                    Triage => (GateStatus, GateStrength),
                    _ => (0, 0),
                };
                if (target == 0) continue;
                var effect = data.Effect(typeEffect.EffectId);
                // These two adopted effects are active in the pinned SDE. Check enablement independently
                // from the compiler output; online/offline modules must keep both references.
                if (effect.Category != EffectCategory.Active) continue;
                foreach (var modifier in data.Modifiers(effect))
                {
                    if (modifier.Func != ModifierFunc.ItemModifier || modifier.Domain != ModifierDomain.Ship
                        || modifier.Operation != (int)ModifierOperation.ModAdd
                        || modifier.ModifiedAttributeId != target || modifier.ModifyingAttributeId != source)
                        continue;
                    // Exclude only the adopted target. Triage's separate 852 -> 104 channel stays compared;
                    // NSA's independent hull warp-strength bonus (6593) remains in legacy's final value.
                    attributes.Add(new(hull.Index, target));
                }
            }
        }
    }
}

/// <summary>Per-source representation differences, from cases/quirks.json; see cases/DEVIATIONS.md.</summary>
internal sealed record Quirks(bool SkillScaledCarriers, HashSet<int> DifferentEffects,
    Dictionary<string, HashSet<int>> NotModeled, Dictionary<string, HashSet<int>> OnlyCompare,
    Dictionary<string, Dictionary<int, string>> Moved, ChargeDamageFold? Fold, HashSet<int>? Handlers,
    HashSet<string> DeclaredOnly);

/// <summary>The reference multiplies charge damage by a character attribute that the engine keeps separate.</summary>
internal sealed record ChargeDamageFold(HashSet<int> Skills, HashSet<int> Attributes, string FactorPath,
    int FactorAttribute);

internal sealed record Tolerance(double Default, Dictionary<string, (double Rel, double Abs)> Overrides)
{
    public bool Close(string key, double expected, double actual)
    {
        var (rel, abs) = Overrides.TryGetValue(key, out var o) ? o : (Default, 1e-12);
        return Math.Abs(expected - actual) <= Math.Max(abs, rel * Math.Max(Math.Abs(expected), Math.Abs(actual)));
    }
}

internal static class CaseFiles
{
    public static Case ReadCase(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var states = new Dictionary<string, string>(StringComparer.Ordinal);
        if (r.TryGetProperty("states", out var s))
            foreach (var p in s.EnumerateObject()) states[p.Name] = p.Value.GetString()!;
        var drones = new Dictionary<string, int>(StringComparer.Ordinal);
        if (r.TryGetProperty("droneActive", out var d))
            foreach (var p in d.EnumerateObject()) drones[p.Name] = p.Value.GetInt32();
        return new(r.GetProperty("id").GetString()!, r.GetProperty("eft").GetString() ?? "", states, drones);
    }

    public static Reference? ReadReference(string root, string source, string id)
    {
        var path = Path.Combine(root, "cases", "ref", source, id + ".json");
        if (!File.Exists(path)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var items = new Dictionary<string, Dictionary<int, double>>(StringComparer.Ordinal);
        foreach (var item in r.GetProperty("items").EnumerateObject())
            items[item.Name] = item.Value.EnumerateObject().ToDictionary(a => int.Parse(a.Name,
                System.Globalization.CultureInfo.InvariantCulture), a => a.Value.GetDouble());
        var stats = new Dictionary<string, double>(StringComparer.Ordinal);
        if (r.TryGetProperty("stats", out var st))
            foreach (var p in st.EnumerateObject()) stats[p.Name] = p.Value.GetDouble();
        var mismatch = new HashSet<(int, int)>();
        if (r.TryGetProperty("dataMismatch", out var dm))
            foreach (var m in dm.EnumerateArray())
                mismatch.Add((m.GetProperty("type").GetInt32(), m.GetProperty("attribute").GetInt32()));
        return new(source, items, stats, mismatch);
    }

    public static Tolerance ReadTolerance(string root)
    {
        var path = Path.Combine(root, "cases", "tolerance.json");
        if (!File.Exists(path)) return new(1e-9, []);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var overrides = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
        foreach (var p in r.GetProperty("overrides").EnumerateObject())
            overrides[p.Name] = (p.Value.TryGetProperty("rel", out var rel) ? rel.GetDouble() : 0,
                p.Value.TryGetProperty("abs", out var abs) ? abs.GetDouble() : 0);
        return new(r.GetProperty("default").GetDouble(), overrides);
    }

    public static Quirks ReadQuirks(string root, string source)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "cases", "quirks.json")));
        var q = doc.RootElement.GetProperty(source);
        static HashSet<int> Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToHashSet();
        static Dictionary<string, HashSet<int>> ByKey(JsonElement e) =>
            e.EnumerateObject().ToDictionary(p => p.Name, p => Ints(p.Value), StringComparer.Ordinal);
        var moved = q.GetProperty("moved").EnumerateObject().ToDictionary(p => p.Name,
            p => p.Value.EnumerateObject().ToDictionary(a => int.Parse(a.Name,
                System.Globalization.CultureInfo.InvariantCulture), a => a.Value.GetString()!), StringComparer.Ordinal);
        ChargeDamageFold? fold = null;
        if (q.TryGetProperty("chargeDamageFold", out var f))
        {
            var factor = f.GetProperty("factor").GetString()!.Split(':');
            fold = new(Ints(f.GetProperty("skills")), Ints(f.GetProperty("attributes")), factor[0],
                int.Parse(factor[1], System.Globalization.CultureInfo.InvariantCulture));
        }
        HashSet<int>? handlers = null;
        var list = Path.Combine(root, "cases", "ref", source, "handlers.json");
        if (File.Exists(list))
        {
            using var h = JsonDocument.Parse(File.ReadAllText(list));
            handlers = Ints(h.RootElement.GetProperty("effects"));
        }
        return new(q.GetProperty("skillScaledCarriers").GetBoolean(), Ints(q.GetProperty("differentEffects")),
            ByKey(q.GetProperty("notModeled")), ByKey(q.GetProperty("onlyCompare")), moved, fold, handlers,
            q.TryGetProperty("declaredOnly", out var d)
                ? d.EnumerateArray().Select(v => v.GetString()!).ToHashSet() : []);
    }

    public static FitInput WithStates(FitInput fit, IReadOnlyDictionary<string, string> states,
        IReadOnlyDictionary<string, int> droneActive)
    {
        var modules = fit.Modules.Select(m => states.TryGetValue(FitInput.Path(m), out var s)
            ? m with { State = Enum.Parse<ModuleState>(s, ignoreCase: true) } : m).ToList();
        var drones = fit.Drones.Select(d => droneActive.TryGetValue($"drone:{d.Index}", out var active)
            ? d with { Active = active } : d).ToList();
        if (droneActive.Keys.Any(p => !drones.Any(d => p == $"drone:{d.Index}")))
            throw new InvalidDataException("Unresolved droneActive path");
        return fit with { Modules = modules, Drones = drones };
    }
}
