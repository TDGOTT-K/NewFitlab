using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Physical weapon hardpoints, admitted before modules and charges acquire instance indexes.</summary>
internal sealed class FitHardpoints
{
    internal const int SubsystemHardpointEffect = 3773;
    private readonly int hull;
    internal double TurretCapacity { get; }
    internal double LauncherCapacity { get; }
    private int turrets, launchers;

    private FitHardpoints(int hull, double turretCapacity, double launcherCapacity)
    {
        this.hull = hull;
        TurretCapacity = turretCapacity;
        LauncherCapacity = launcherCapacity;
    }

    /// <summary>SDE 3503375 has no modifierInfo dependencies on 101/102 or subsystem bonuses 1368/1369.
    /// Effect 3773 is passive and adds the subsystem's declared bonuses, including while offline.
    /// Resolve accepted subsystems first, irrespective of their position in the module input.
    /// Pinned subsystems have no rig-size or hardpoint-use markers;
    /// the shared module admission decisions select their occupants exactly once.</summary>
    public static FitHardpoints Resolve(StaticData data, FitInput fit, bool[] subsystems)
    {
        ref readonly var type = ref data.Type(fit.HullTypeId);
        var turret = FitHullLayout.Turret(data, type) ?? data.Attribute(FitHullLayout.TurretAttribute).DefaultValue;
        var launcher = FitHullLayout.Launcher(data, type)
            ?? data.Attribute(FitHullLayout.LauncherAttribute).DefaultValue;
        for (var i = 0; i < fit.Modules.Count; i++)
        {
            if (!subsystems[i]) continue;
            var module = fit.Modules[i];
            if (module.TypeId < 0) continue;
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
        var markers = FitWeaponOutput.Hardpoints(data, data.Type(module.TypeId));
        if (markers.Turret)
            admitted &= Within(++turrets, TurretCapacity, "TURRET_OVERFLOW", "turret");
        if (markers.Launcher)
            admitted &= Within(++launchers, LauncherCapacity, "LAUNCHER_OVERFLOW", "launcher");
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
