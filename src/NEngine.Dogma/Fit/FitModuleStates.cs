using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Cold admission of the requested structured module state, independent of its position.</summary>
public static class FitModuleStates
{
    /// <summary>Declared states supported by the type's effects; online is not activation.</summary>
    public static bool Accepts(StaticData data, in TypeRow type, ModuleState state)
        => Enum.IsDefined(state) && (Capabilities(data, type) & (1 << (int)state)) != 0;

    public static IReadOnlyList<ModuleState> AcceptedStates(StaticData data, in TypeRow type)
        => MetadataStates(data, type);

    /// <summary>Meaningful GUI choices from the same SDE effects used by Dogma. Effect 16 is online,
    /// not activation, despite its Active category. Target/area activation is meaningful at runtime.</summary>
    public static IReadOnlyList<ModuleState> MetadataStates(StaticData data, in TypeRow type)
    {
        var capabilities = Capabilities(data, type);
        var states = new List<ModuleState>();
        foreach (var state in Enum.GetValues<ModuleState>())
            if ((capabilities & (1 << (int)state)) != 0) states.Add(state);
        return states.AsReadOnly();
    }

    private static int Capabilities(StaticData data, in TypeRow type)
    {
        var capabilities = (1 << (int)ModuleState.Offline) | (1 << (int)ModuleState.Online);
        foreach (var entry in data.TypeEffects(type))
        {
            ref readonly var effect = ref data.Effect(entry.EffectId);
            if (effect.EffectId == OnlineEffect) continue;
            if (effect.Category is EffectCategory.Active or EffectCategory.Target or EffectCategory.Area)
                capabilities |= 1 << (int)ModuleState.Active;
            if (effect.Category == EffectCategory.Overload) capabilities |= 1 << (int)ModuleState.Overload;
        }
        return capabilities;
    }

    internal const int OnlineEffect = 16;

    /// <summary>
    /// Only declared states may reach subsystem selection, occupancy, hardpoints or instances.
    /// Reject the whole input, including its charge; never normalize an undeclared byte to a live state.
    /// Position diagnostics are collected independently by the caller before this decision.
    /// Effect capability is checked separately after this raw enum decision.
    /// </summary>
    internal static bool AdmitDeclared(FitModule module, int input, List<FitIssue> issues)
    {
        if (Enum.IsDefined(module.State)) return true;
        issues.Add(new(IssueSeverity.Error, "MODULE_STATE_INVALID", FitInput.Path(module),
            FormattableString.Invariant($"input {input}, module {module.TypeId}, requested state {(byte)module.State}")
                + ": state is not a declared ModuleState member"));
        return false;
    }

    /// <summary>Reject unsupported requests without occupying slots or creating module/charge sources.</summary>
    internal static bool Admit(StaticData data, in TypeRow type, FitModule module, int input,
        List<FitIssue> issues)
    {
        if (Accepts(data, type, module.State)) return true;
        issues.Add(new(IssueSeverity.Error, "MODULE_STATE_UNSUPPORTED", FitInput.Path(module),
            FormattableString.Invariant($"input {input}, module {module.TypeId}, requested state {module.State}")
                + ": type has no corresponding activation or overload effect"));
        return false;
    }
}
