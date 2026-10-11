using System;
using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

/// <summary>Cold admission of raw structured positions, before physical or identity admission.</summary>
internal static class FitPositions
{
    /// <summary>
    /// Rack membership and the index lower bound are independent of SDE rack compatibility and capacity.
    /// Preserve independent diagnostics for malformed rack, index and state; none is inferred or rewritten.
    /// The caller excludes rejected inputs before subsystem selection and any rack array lookup.
    /// </summary>
    public static bool Module(FitInput fit, int input, List<FitIssue> issues)
    {
        var module = fit.Modules[input];
        var admitted = true;
        if (!Enum.IsDefined(module.Rack))
        {
            issues.Add(new(IssueSeverity.Error, "MODULE_RACK_INVALID", FitInput.Path(module),
                ModuleIdentity(input, module) + ": rack is not a declared Rack member"));
            admitted = false;
        }
        if (module.Index < 0)
        {
            issues.Add(new(IssueSeverity.Error, "MODULE_INDEX_NEGATIVE", FitInput.Path(module),
                ModuleIdentity(input, module) + ": module index must be nonnegative"));
            admitted = false;
        }
        // Do not short circuit: malformed positions must still report an independently invalid state.
        admitted &= FitModuleStates.AdmitDeclared(module, input, issues);
        return admitted;
    }

    /// <summary>
    /// Drone indexes name groups, not launch positions, so there is no upper capacity bound here.
    /// Count and active-count validation stays a separate decision in FitDroneAdmission.
    /// Valid gaps retain their requested indexes and input order.
    /// </summary>
    public static bool Drone(FitInput fit, int input, List<FitIssue> issues)
    {
        var drone = fit.Drones[input];
        if (drone.Index >= 0) return true;
        issues.Add(new(IssueSeverity.Error, "DRONE_GROUP_INDEX_NEGATIVE", $"drone:{drone.Index}",
            FormattableString.Invariant($"input {input}, drone {drone.TypeId}, requested index {drone.Index}")
                + ": drone group index must be nonnegative"));
        return false;
    }

    private static string ModuleIdentity(int input, FitModule module)
        => FormattableString.Invariant($"input {input}, module {module.TypeId}, requested rack {module.Rack}, ")
            + FormattableString.Invariant($"requested index {module.Index}");
}
