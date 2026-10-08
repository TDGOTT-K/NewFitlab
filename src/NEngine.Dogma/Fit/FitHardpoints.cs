using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Physical weapon hardpoints, admitted before modules and charges acquire instance indexes.</summary>
internal sealed class FitHardpoints
{
    internal const int SubsystemHardpointEffect = 3773;
    private readonly int hull;
    private readonly double turretCapacity, launcherCapacity;
    private int turrets, launchers;

    private FitHardpoints(int hull, double turretCapacity, double launcherCapacity)
    {
        this.hull = hull;
        this.turretCapacity = turretCapacity;
        this.launcherCapacity = launcherCapacity;
    }

    /// <summary>SDE 3503375 has no modifierInfo dependencies on 101/102 or subsystem bonuses 1368/1369.
    /// Effect 3773 is passive and adds the subsystem's declared bonuses, including while offline.
    /// Resolve accepted subsystems first, irrespective of their position in the module input.
    /// Pinned subsystems have no rig-size or hardpoint-use markers;
    /// rack and hull admission decide acceptance.</summary>
    public static FitHardpoints Resolve(StaticData data, FitInput fit, int[] slots)
    {
        ref readonly var type = ref data.Type(fit.HullTypeId);
        var turret = Base(data, type, 102);
        var launcher = Base(data, type, 101);
        foreach (var module in fit.Modules)
        {
            if (module.Rack != Rack.Sub || module.Index >= slots[(int)Rack.Sub] || module.TypeId < 0) continue;
            if (!FitHullCompatibility.Allows(data, fit.HullTypeId, module.TypeId)) continue;
            ref readonly var subsystem = ref data.Type(module.TypeId);
            foreach (var effect in data.TypeEffects(subsystem))
            {
                if (effect.EffectId != SubsystemHardpointEffect) continue;
                turret += Base(data, subsystem, 1368);
                launcher += Base(data, subsystem, 1369);
            }
        }
        return new(fit.HullTypeId, turret, launcher);
    }

    /// <summary>Explicit turretFitted (42) and launcherFitted (40) markers each consume one hardpoint.
    /// Count in module input order after rack/rig admission, independent of online state and charge validity.
    /// No marker means no hardpoint consumption; weapon families are never inferred from groups or skills.</summary>
    public bool Admit(StaticData data, FitModule module, string path, List<FitIssue> issues)
    {
        if (module.TypeId < 0) return true;
        var admitted = true;
        foreach (var effect in data.TypeEffects(data.Type(module.TypeId)))
        {
            if (effect.EffectId == 42)
                admitted &= Within(++turrets, turretCapacity, "TURRET_OVERFLOW", "turret");
            if (effect.EffectId == 40)
                admitted &= Within(++launchers, launcherCapacity, "LAUNCHER_OVERFLOW", "launcher");
        }
        return admitted;

        bool Within(int fitted, double capacity, string code, string kind)
        {
            if (fitted <= capacity) return true;
            issues.Add(new(IssueSeverity.Error, code, path,
                FormattableString.Invariant($"module {module.TypeId}: {kind} hardpoint {fitted}, ") +
                FormattableString.Invariant($"hull {hull}: capacity {capacity}")));
            return false;
        }
    }

    private static double Base(StaticData data, in TypeRow type, int attribute)
        => data.TryGetTypeAttribute(type, attribute, out var value) ? value : data.Attribute(attribute).DefaultValue;
}
