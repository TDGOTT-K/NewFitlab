using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Cold admission of the requested structured module state, independent of its position.</summary>
public static class FitModuleStates
{
    /// <summary>Admission is enum membership, not effect capability. Keep that existing contract.</summary>
    public static bool Accepts(ModuleState state) => Enum.IsDefined(state);

    /// <summary>Declared activation/overload capabilities; this does not narrow admission.</summary>
    public static IReadOnlyList<ModuleState> Declared(StaticData data, in TypeRow type)
    {
        var active = false;
        var overload = false;
        foreach (var row in data.TypeEffects(type))
        {
            var required = Required(data.Effect(row.EffectId));
            active |= required == ModuleState.Active;
            overload |= required == ModuleState.Overload;
        }
        var states = new List<ModuleState> { ModuleState.Offline, ModuleState.Online };
        if (active) states.Add(ModuleState.Active);
        if (overload) states.Add(ModuleState.Overload);
        return states;
    }

    /// <summary>Accepted request states in wire order; invalid enum bytes are never advertised.</summary>
    public static IReadOnlyList<ModuleState> Accepted()
    {
        var states = new List<ModuleState>();
        foreach (var state in Enum.GetValues<ModuleState>())
            if (Accepts(state)) states.Add(state);
        return states;
    }

    /// <summary>The online activation marker is not an active capability. Target/area effects require
    /// activation but remain outside static EffectLive; capabilities do not promise runtime support.</summary>
    internal static ModuleState? Required(in EffectDef effect) => effect.EffectId == 16
        ? ModuleState.Online : effect.Category switch
    {
        EffectCategory.Passive or EffectCategory.System => ModuleState.Offline,
        EffectCategory.Online => ModuleState.Online,
        EffectCategory.Active or EffectCategory.Target or EffectCategory.Area => ModuleState.Active,
        EffectCategory.Overload => ModuleState.Overload,
        _ => null,
    };

    /// <summary>
    /// Only declared states may reach subsystem selection, occupancy, hardpoints or instances.
    /// Reject the whole input, including its charge; never normalize an undeclared byte to a live state.
    /// Position diagnostics are collected independently by the caller before this decision.
    /// Declared states retain their existing physical admission and effect enablement semantics.
    /// </summary>
    internal static bool Admit(FitModule module, int input, List<FitIssue> issues)
    {
        if (Accepts(module.State)) return true;
        issues.Add(new(IssueSeverity.Error, "MODULE_STATE_INVALID", FitInput.Path(module),
            FormattableString.Invariant($"input {input}, module {module.TypeId}, requested state {(byte)module.State}")
                + ": state is not a declared ModuleState member"));
        return false;
    }
}
