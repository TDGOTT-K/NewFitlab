using System;
using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

/// <summary>Cold admission of the requested structured module state, independent of its position.</summary>
internal static class FitModuleStates
{
    /// <summary>
    /// Only declared states may reach subsystem selection, occupancy, hardpoints or instances.
    /// Reject the whole input, including its charge; never normalize an undeclared byte to a live state.
    /// Position diagnostics are collected independently by the caller before this decision.
    /// Declared states retain their existing physical admission and effect enablement semantics.
    /// </summary>
    public static bool Admit(FitModule module, int input, List<FitIssue> issues)
    {
        if (Enum.IsDefined(module.State)) return true;
        issues.Add(new(IssueSeverity.Error, "MODULE_STATE_INVALID", FitInput.Path(module),
            FormattableString.Invariant($"input {input}, module {module.TypeId}, requested state {(byte)module.State}")
                + ": state is not a declared ModuleState member"));
        return false;
    }
}
