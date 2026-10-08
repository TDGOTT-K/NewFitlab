using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Explicit SDE rack declarations shared by EFT import and physical module admission.</summary>
internal static class FitModuleRacks
{
    /// <summary>
    /// SDE 3503375 slot effects declare the rack independently of category, name, skills and state.
    /// Missing declarations remain missing; no rack is inferred for special or unresolved inputs.
    /// The pinned data has at most one of these markers per type. Preserve EFT's effect-order lookup.
    /// </summary>
    public static Rack? Declared(StaticData data, in TypeRow type)
    {
        foreach (var effect in data.TypeEffects(type))
        {
            var rack = Marker(effect.EffectId);
            if (rack is not null) return rack;
        }
        return null;
    }

    /// <summary>
    /// Exclude only explicit conflicts, keeping the caller's original path and requested rack.
    /// The shared admission pass calls this before selecting subsystem bonuses or consuming positions
    /// and hardpoints, so a later valid occupant remains eligible and no rejected charge is instantiated.
    /// Capacity, hull and rig diagnostics remain separate decisions.
    /// </summary>
    public static bool Admit(StaticData data, FitModule module, string path, List<FitIssue> issues)
    {
        if (module.TypeId < 0) return true;
        var declared = Declared(data, data.Type(module.TypeId));
        if (declared is null || declared == module.Rack) return true;

        issues.Add(new(IssueSeverity.Error, "MODULE_RACK_MISMATCH", path,
            FormattableString.Invariant($"module {module.TypeId}: declared rack {declared}, ")
                + $"requested rack {module.Rack}"));
        return false;
    }

    private static Rack? Marker(int effect) => effect switch
    {
        11 => Rack.Low,
        13 => Rack.Med,
        12 => Rack.High,
        2663 => Rack.Rig,
        3772 => Rack.Sub,
        _ => null,
    };
}
