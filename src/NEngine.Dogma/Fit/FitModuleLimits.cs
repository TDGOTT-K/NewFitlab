using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Raw, explicit SDE fitting limits applied after physical module admission.</summary>
internal static class FitModuleLimits
{
    private const int MaxGroupFitted = 1544, MaxTypeFitted = 2431;

    /// <summary>
    /// Resolve declarations only from physically admitted modules, never from unrelated types in the SDE.
    /// All admitted peers of a declaring module share its group allowance, even distinct/undeclaring types.
    /// SDE 3503375's positive group declarations agree within each group; the minimum expresses their scope.
    /// Type allowances are separate and apply only to identical type IDs. Missing/zero means no declaration.
    /// Use raw declarations: hull-modified maxGroupFitted (e.g. FAX capacitor boosters) is not a fit limit.
    /// </summary>
    public static void Apply(StaticData data, FitModuleAdmission.Decision[] modules)
    {
        var groupLimits = new Dictionary<int, double>();
        var typeLimits = new Dictionary<int, double>();
        foreach (var decision in modules)
        {
            if (decision.Module is not { TypeId: >= 0 } module) continue;
            ref readonly var type = ref data.Type(module.TypeId);
            Declare(data, type, MaxGroupFitted, type.GroupId, groupLimits);
            Declare(data, type, MaxTypeFitted, type.TypeId, typeLimits);
        }

        // Most fits declare no count limits. Avoid counters and the second traversal for that common case.
        if (groupLimits.Count == 0 && typeLimits.Count == 0) return;
        var groups = new Dictionary<int, int>();
        var types = new Dictionary<int, int>();
        for (var i = 0; i < modules.Length; i++)
        {
            var decision = modules[i];
            if (decision.Module is not { TypeId: >= 0 } module) continue;
            ref readonly var type = ref data.Type(module.TypeId);
            var groupCount = groups.GetValueOrDefault(type.GroupId) + 1;
            var typeCount = types.GetValueOrDefault(type.TypeId) + 1;
            // Check both independently, but commit neither counter when either limit rejects the module.
            var admitted = Within(groupLimits, type.GroupId, groupCount, "MODULE_GROUP_LIMIT", "group",
                module, decision.Issues);
            admitted &= Within(typeLimits, type.TypeId, typeCount, "MODULE_TYPE_LIMIT", "type",
                module, decision.Issues);
            if (!admitted)
            {
                modules[i] = decision with { Module = null };
                continue;
            }
            // A declaration-free group/type cannot affect any later decision in this fit.
            if (groupLimits.ContainsKey(type.GroupId)) groups[type.GroupId] = groupCount;
            if (typeLimits.ContainsKey(type.TypeId)) types[type.TypeId] = typeCount;
        }
    }

    private static void Declare(StaticData data, in TypeRow type, int attribute, int key,
        Dictionary<int, double> limits)
    {
        if (!data.TryGetTypeAttribute(type, attribute, out var limit) || limit <= 0) return;
        if (!limits.TryGetValue(key, out var previous) || limit < previous) limits[key] = limit;
    }

    private static bool Within(Dictionary<int, double> limits, int key, int count, string code, string kind,
        FitModule module, List<FitIssue> issues)
    {
        if (!limits.TryGetValue(key, out var limit) || count <= limit) return true;
        issues.Add(new(IssueSeverity.Error, code, FitInput.Path(module),
            FormattableString.Invariant($"module {module.TypeId}: {kind} {key}, fitted {count}, limit {limit}")));
        return false;
    }
}
