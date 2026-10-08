using System;
using System.Collections.Generic;
using System.Text;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Physical compatibility from explicit SDE hull type/group alternatives, independent of state.</summary>
internal static class FitHullCompatibility
{
    /// <summary>Complete canFitShipGroup01..20, canFitShipType1..12 and fitsToShipType declarations in
    /// SDE 3503375. All present values are positive integral IDs with units 115 (group) or 116 (type);
    /// none has modifierInfo dependencies. Missing attributes do not contribute their default zero.
    /// Pyfa v2.68.0 Fit.canFit and frozen legacy EveHullInstallation both accept ANY declared alternative.
    /// The complete zip has 889 declaring types; module/subsystem categories contribute 1421/48 values.
    /// This rule covers declared hull compatibility only, not structure-category or subsystem-slot policies.
    /// No declarations means unrestricted here: descriptions, skills and module families are not policy.</summary>
    public static bool Allows(StaticData data, int hullTypeId, int moduleTypeId)
    {
        if (moduleTypeId < 0) return true;
        ref readonly var hull = ref data.Type(hullTypeId);
        var restricted = false;
        foreach (var attribute in data.TypeAttributes(data.Type(moduleTypeId)))
        {
            var kind = Declaration(attribute.AttributeId);
            if (kind == HullId.None) continue;
            restricted = true;
            if (attribute.Value == (kind == HullId.Group ? hull.GroupId : hull.TypeId)) return true;
        }
        return !restricted;
    }

    /// <summary>Report one deterministic error per incompatible module at its original input path.
    /// The caller excludes the module and its charge before instance allocation or hardpoint consumption.</summary>
    public static bool Admit(StaticData data, int hullTypeId, int moduleTypeId, string path,
        List<FitIssue> issues)
    {
        if (Allows(data, hullTypeId, moduleTypeId)) return true;
        ref readonly var hull = ref data.Type(hullTypeId);
        issues.Add(new(IssueSeverity.Error, "HULL_RESTRICTION", path,
            FormattableString.Invariant($"module {moduleTypeId}: hull {hullTypeId} (group {hull.GroupId}) ") +
            "requires one of " + Alternatives(data, moduleTypeId)));
        return false;
    }

    // Rejection-only diagnostic: source attribute IDs make each alternative traceable to the pinned SDE.
    private static string Alternatives(StaticData data, int moduleTypeId)
    {
        var text = new StringBuilder();
        foreach (var attribute in data.TypeAttributes(data.Type(moduleTypeId)))
        {
            var kind = Declaration(attribute.AttributeId);
            if (kind == HullId.None) continue;
            if (text.Length > 0) text.Append(", ");
            text.Append(kind == HullId.Group ? "group " : "type ");
            text.Append(FormattableString.Invariant($"{attribute.Value} (attribute {attribute.AttributeId})"));
        }
        return text.ToString();
    }

    private enum HullId : byte { None, Group, Type }

    private static HullId Declaration(int attribute) => attribute switch
    {
        // canFitShipGroup01..04
        1298 or 1299 or 1300 or 1301 => HullId.Group,
        // canFitShipGroup05..10
        1872 or 1879 or 1880 or 1881 or 2065 or 2396 => HullId.Group,
        // canFitShipGroup11..20 (13..20 currently have no values)
        2476 or 2477 or 2478 or 2479 or 2480 or 2481 or 2482 or 2483 or 2484 or 2485 => HullId.Group,
        // canFitShipType1..4 and fitsToShipType (subsystems)
        1302 or 1303 or 1304 or 1305 or 1380 => HullId.Type,
        // canFitShipType5..12
        1944 or 2103 or 2463 or 2486 or 2487 or 2488 or 2758 or 5948 => HullId.Type,
        _ => HullId.None,
    };
}
