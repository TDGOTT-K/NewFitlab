using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Cold admission of the requested structured module state, independent of its position.</summary>
public static class FitModuleStates
{
    /// <summary>Actual admission remains enum-based, not restricted by a type's effects.</summary>
    public static bool Accepts(ModuleState state) => Enum.IsDefined(state);

    public static IReadOnlyList<ModuleState> AcceptedStates { get; } = Accepted();

    /// <summary>Meaningful GUI choices from the same SDE effects used by Dogma. Effect 16 is online,
    /// not activation, despite its Active category. Target/area activation is meaningful at runtime.</summary>
    public static IReadOnlyList<ModuleState> MetadataStates(StaticData data, in TypeRow type)
    {
        var active = false;
        var overload = false;
        foreach (var entry in data.TypeEffects(type))
        {
            ref readonly var effect = ref data.Effect(entry.EffectId);
            if (effect.EffectId == OnlineEffect) continue;
            active |= effect.Category is EffectCategory.Active or EffectCategory.Target or EffectCategory.Area;
            overload |= effect.Category == EffectCategory.Overload;
        }
        var states = new List<ModuleState> { ModuleState.Offline, ModuleState.Online };
        if (active) states.Add(ModuleState.Active);
        if (overload) states.Add(ModuleState.Overload);
        return states.AsReadOnly();
    }

    internal const int OnlineEffect = 16;

    private static IReadOnlyList<ModuleState> Accepted()
    {
        var states = new List<ModuleState>();
        foreach (var state in Enum.GetValues<ModuleState>())
            if (Accepts(state)) states.Add(state);
        return states.AsReadOnly();
    }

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
