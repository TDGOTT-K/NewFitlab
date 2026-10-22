using NEngine.Dogma.Fit;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Determinism;

namespace NEngine.Rules.Eve.Combat.Fitted;

public sealed record ThermalRack(int Slots, double Dissipation, double Attenuation);
public sealed record ThermalMember(string Path, int Item, int Rack, int Slot, bool Online, bool Overloaded,
    double Capacity, double Hitpoints, double Generation, double Damage, bool CanOverload,
    CompiledSampleKey[] Samples);
public sealed record ThermalDefinition(ThermalRack[] Racks, ThermalMember[] Members, int TotalSlots);
public sealed record LiveWeaponSlots(int Cycle, int Cost, int Damage, double ChargeDamage);

internal static class ThermalAdmission
{
    internal static ThermalDefinition? Build(CompiledFit fit, string ship, ulong seed,
        IReadOnlyDictionary<string, double>? hitpoints, IReadOnlyDictionary<string, string>? identities)
    {
        var values = fit.Evaluate().Items;
        double H(int a) => values["ship"][a];
        var racks = new[] { new ThermalRack((int)H(14), H(1179), H(1259)),
            new ThermalRack((int)H(13), H(1196), H(1261)), new ThermalRack((int)H(12), H(1198), H(1262)) };
        var members = new List<ThermalMember>();
        var unproven = ThermalEligibility.UnprovenCapacityRacks(fit);
        if (racks[0].Slots > 8 || racks[1].Slots > 8 || racks[2].Slots > 8)
            throw new ArgumentException("Runtime heat supports at most eight slots per rack.", nameof(fit));
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module || item.Path is null) continue;
            var parts = item.Path.Split(':');
            var rack = parts[0] switch { "high" => 0, "med" => 1, "low" => 2, _ => -1 };
            if (rack < 0) continue;
            var a = values[item.Path];
            var capacity = a[9];
            var hp = hitpoints?.GetValueOrDefault(item.Path, capacity) ?? capacity;
            if (!double.IsFinite(hp) || hp <= 0 || hp > capacity)
                throw new ArgumentException("Initial module durability outside fitted capacity.", nameof(hitpoints));
            var overload = false;
            foreach (var effect in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
                if (effect.IsDefault && (effect.EffectId is 10 or 34 && item.GroupId != 53
                    || effect.EffectId is 101 or 103 or 104 or 4 or 27 or 6188 or 6186 or 6187 or 6197
                        or 6184 or 48 or 6470 or 6422 or 6424 or 39 or 6426 or 6425)) overload = true;
            overload &= FitModuleStates.Accepts(fit.Data, fit.Data.Type(item.TypeId), ModuleState.Overload);
            overload &= (unproven & (1 << rack)) == 0;
            members.Add(new(item.Path, item.Index, rack, int.Parse(parts[1],
                System.Globalization.CultureInfo.InvariantCulture), item.State != ModuleState.Offline,
                item.State == ModuleState.Overload, capacity, hp, H(1224) * a.GetValueOrDefault(1180),
                a.GetValueOrDefault(1211), overload, []));
        }
        if (!members.Exists(m => m.CanOverload)) return null;
        for (var m = 0; m < members.Count; m++)
        {
            var samples = new CompiledSampleKey[members.Count];
            for (var t = 0; t < members.Count; t++)
                samples[t] = SampleKeyCompiler.Compile([
                    new("version", Text: "sha256-canonical-v1"), new("seed", Unsigned: seed),
                    new("source", Text: ship),
                    new("ability", Text: identities?.GetValueOrDefault(members[m].Path, members[m].Path)
                        ?? members[m].Path),
                    new("rule", Text: "thermal-module-damage-v1"),
                    new("target", Text: identities?.GetValueOrDefault(members[t].Path, members[t].Path)
                        ?? members[t].Path),
                ], "ordinal");
            members[m] = members[m] with { Samples = samples };
        }
        if (hitpoints is not null)
            foreach (var path in hitpoints.Keys)
                if (!members.Exists(m => m.Path == path))
                    throw new ArgumentException("Unknown initial module durability path.", nameof(hitpoints));
        var compiled = new ThermalMember[members.Count];
        members.CopyTo(compiled);
        return new(racks, compiled, (int)(H(14) + H(13) + H(12) + H(1137)));
    }
}
