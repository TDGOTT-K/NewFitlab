using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Rig-size admission uses the pinned type attributes before any instance or effect exists.</summary>
internal static class FitRigSizes
{
    private const int RigSizeAttribute = 1547;

    /// <summary>
    /// SDE 3503375 declares sizes 1-4 on every published rig, including structure rigs, and on rig-capable
    /// ships and structures. The attribute default is zero; published hulls without a size also have no
    /// rig slots. Missing declarations do not evidence a size mismatch: slot admission is separate.
    /// Unpublished rigs can also omit size; do not replace their absence with the attribute default.
    /// Identify rigs by their SDE slot effect, independent of the caller's rack or module state.
    /// </summary>
    public static bool Admit(StaticData data, int hullTypeId, int moduleTypeId, string path,
        List<FitIssue> issues)
    {
        // Preserve the instance builder's unresolved-type sentinel.
        if (moduleTypeId < 0) return true;
        ref readonly var rig = ref data.Type(moduleTypeId);
        if (FitModuleRacks.Declared(data, rig) != Rack.Rig) return true;
        ref readonly var hull = ref data.Type(hullTypeId);
        if (!data.TryGetTypeAttribute(hull, RigSizeAttribute, out var hullSize)) return true;
        if (!data.TryGetTypeAttribute(rig, RigSizeAttribute, out var rigSize)) return true;
        if (hullSize == rigSize) return true;

        // Matching numeric values cover ships and structures without category-specific size tables.
        // Keep the original input path and numeric identities, even though this rig has no instance.
        issues.Add(FitIssue.RigSize(path, hullTypeId, hullSize, moduleTypeId, rigSize));
        return false;
    }
}
