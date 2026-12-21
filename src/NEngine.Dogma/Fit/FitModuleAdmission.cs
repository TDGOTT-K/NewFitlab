using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>One input-order occupancy decision, shared by capacities, hardpoints and instances.</summary>
internal static class FitModuleAdmission
{
    internal readonly record struct Decision(FitModule? Module, List<FitIssue> Issues);

    public static Decision[] Resolve(StaticData data, FitInput fit, List<FitIssue> issues, out FitLayout layout)
    {
        var eligible = new bool[fit.Modules.Count];
        var positions = new bool[fit.Modules.Count];
        var diagnostics = new List<FitIssue>[fit.Modules.Count];
        for (var i = 0; i < fit.Modules.Count; i++)
        {
            var module = fit.Modules[i];
            var path = FitInput.Path(module);
            var errors = diagnostics[i] = [];
            positions[i] = FitPositions.Module(fit, i, errors);
            // Position and state diagnostics are independent. Unresolved positional placeholders still
            // reach the existing type admission, while known types use their actual effect metadata.
            var state = !Enum.IsDefined(module.State) || !data.TryGetType(module.TypeId, out var type)
                || FitModuleStates.Admit(data, type, module, i, errors);
            if (!positions[i]) continue;
            if (!state) continue;
            if (!FitMutation.Matches(module.TypeId, module.Mutation, path, errors)) continue;
            eligible[i] = FitHullCompatibility.Admit(data, fit.HullTypeId, module.TypeId, path, errors)
                && FitRigSizes.Admit(data, fit.HullTypeId, module.TypeId, path, errors);
            // Evaluate rack declarations independently so existing physical diagnostics are retained.
            eligible[i] &= FitModuleRacks.Admit(data, module, path, errors);
        }

        // Subsystem slots come only from the hull. Select their occupants before resolving other racks,
        // including when subsystems follow weapons in the input. Pinned subsystem bonus sources have
        // neither rig-size restrictions, hardpoint-use markers nor quantity-limit declarations.
        var subsystems = new bool[fit.Modules.Count];
        var occupants = new Dictionary<(Rack Rack, int Index), int>();
        ref readonly var hull = ref data.Type(fit.HullTypeId);
        var subsystemSlots = FitHullLayout.Slot(data, hull, Rack.Sub) ?? data.Attribute(1367).DefaultValue;
        for (var i = 0; i < fit.Modules.Count; i++)
        {
            var module = fit.Modules[i];
            if (module.Rack != Rack.Sub || !eligible[i] || module.Index >= subsystemSlots) continue;
            subsystems[i] = Occupy(fit, i, occupants, diagnostics[i]);
        }

        // Keep existing rack-first overflow diagnostics, followed by other errors in input order.
        var slots = FitSlots.Resolve(data, fit, positions, subsystems, issues);
        var hardpoints = FitHardpoints.Resolve(data, fit, subsystems);
        layout = new(slots, hardpoints.TurretCapacity, hardpoints.LauncherCapacity);
        var limits = FitModuleLimits.Resolve(data, fit, eligible);
        var admitted = new Decision[fit.Modules.Count];
        for (var i = 0; i < fit.Modules.Count; i++)
        {
            var module = fit.Modules[i];
            var errors = diagnostics[i];
            admitted[i] = new(null, errors);
            if (!eligible[i] || module.Index >= layout[module.Rack]) continue;
            if (module.Rack == Rack.Sub)
            {
                if (!subsystems[i]) continue;
            }
            else if (Conflict(fit, i, occupants, errors)) continue;
            if (!hardpoints.Admit(data, module, FitInput.Path(module), errors)) continue;
            // Pinned quantity-limited types have no turretFitted/launcherFitted markers (42/40),
            // so quantity rejection cannot reserve a hardpoint. It must not reserve a position either.
            // Check after physical admission so rejected physical candidates consume no allowance.
            if (!limits.Admit(module, errors)) continue;
            if (module.Rack != Rack.Sub) occupants.Add((module.Rack, module.Index), i);
            admitted[i] = new(module, errors);
        }
        return admitted;
    }

    private static bool Occupy(FitInput fit, int input, Dictionary<(Rack Rack, int Index), int> occupants,
        List<FitIssue> issues)
    {
        if (Conflict(fit, input, occupants, issues)) return false;
        var module = fit.Modules[input];
        occupants.Add((module.Rack, module.Index), input);
        return true;
    }

    private static bool Conflict(FitInput fit, int input, Dictionary<(Rack Rack, int Index), int> occupants,
        List<FitIssue> issues)
    {
        var module = fit.Modules[input];
        if (!occupants.TryGetValue((module.Rack, module.Index), out var first)) return false;
        // Input ordinals distinguish even identical modules at the same path; no issue schema change.
        issues.Add(new(IssueSeverity.Error, "MODULE_SLOT_OCCUPIED", FitInput.Path(module),
            Identity(input, module) + ": position already occupied by " + Identity(first, fit.Modules[first])));
        return true;
    }

    private static string Identity(int input, FitModule module)
        => FormattableString.Invariant($"input {input}, module {module.TypeId}, state {module.State}")
            + (module.ChargeTypeId is { } charge ? FormattableString.Invariant($", charge {charge}") : "");
}
