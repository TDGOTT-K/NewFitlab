using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Loaded-charge admission from explicit pinned SDE declarations, before creating instances.</summary>
public static class FitCharges
{
    private const int ChargeSizeAttribute = 128;

    /// <summary>
    /// chargeGroup1..5 are the module's supported groups; chargeSize is compared only when both types
    /// declare it. Missing declarations supply no mismatch evidence, not a size of zero. In particular,
    /// launchers and capacitor boosters often have no size: do not invent size or capacity rules for them.
    /// Admission is independent of module state, and retains unresolved-type sentinels.
    /// </summary>
    internal static bool Admit(StaticData data, int moduleTypeId, int chargeTypeId, string path,
        List<FitIssue> issues)
    {
        if (moduleTypeId < 0 || chargeTypeId < 0) return true;
        ref readonly var module = ref data.Type(moduleTypeId);
        ref readonly var charge = ref data.Type(chargeTypeId);
        var admitted = true;
        if (!SupportedGroup(data, module, charge.GroupId, out _))
        {
            issues.Add(FitIssue.ChargeGroup(path, moduleTypeId, chargeTypeId, charge.GroupId));
            admitted = false;
        }
        if (data.TryGetTypeAttribute(module, ChargeSizeAttribute, out var moduleSize)
            && data.TryGetTypeAttribute(charge, ChargeSizeAttribute, out var chargeSize)
            && moduleSize != chargeSize)
        {
            issues.Add(FitIssue.ChargeSize(path, moduleTypeId, moduleSize, chargeTypeId, chargeSize));
            admitted = false;
        }
        return admitted;
    }

    /// <summary>Catalog compatibility requires positive group evidence, unlike bounded mismatch admission.</summary>
    public static bool DeclaredCompatible(StaticData data, in TypeRow module, in TypeRow charge)
        => SupportedGroup(data, module, charge.GroupId, out var declared) && declared
            && (!data.TryGetTypeAttribute(module, ChargeSizeAttribute, out var moduleSize)
                || !data.TryGetTypeAttribute(charge, ChargeSizeAttribute, out var chargeSize)
                || moduleSize == chargeSize);

    private static bool SupportedGroup(StaticData data, in TypeRow module, int chargeGroup, out bool declared)
    {
        ReadOnlySpan<int> groupAttributes = [604, 605, 606, 609, 610];
        declared = false;
        foreach (var attribute in groupAttributes)
        {
            if (!data.TryGetTypeAttribute(module, attribute, out var group) || group == 0) continue;
            declared = true;
            if (group == chargeGroup) return true;
        }
        // Without a supported-group set, this bounded check cannot decide compatibility.
        return !declared;
    }
}
