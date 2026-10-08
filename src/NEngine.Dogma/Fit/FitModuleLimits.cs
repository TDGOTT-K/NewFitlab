using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Raw, explicit SDE fitting limits applied after physical module admission.</summary>
internal static class FitModuleLimits
{
    private const int MaxGroupFitted = 1544, MaxTypeFitted = 2431;

    /// <summary>
    /// Resolve declarations only from retained modules, never from unrelated types in the SDE.
    /// All retained peers of a declaring module share its group allowance, even distinct/undeclaring types.
    /// SDE 3503375's positive group declarations agree within each group; the minimum expresses their scope.
    /// Type allowances are separate and apply only to identical type IDs. Missing/zero means no declaration.
    /// Use raw declarations: hull-modified maxGroupFitted (e.g. FAX capacitor boosters) is not a fit limit.
    /// A candidate checks retained peers and its own limit in input order.
    /// If earlier undeclaring peers fill that limit, the declaring candidate is rejected.
    /// Rejected declarers leave later undeclaring peers unrestricted.
    /// Counts and declarations are committed together only after both constraints pass.
    /// </summary>
    public static void Apply(StaticData data, FitModuleAdmission.Decision[] modules)
    {
        var groups = new Dictionary<int, Allowance>();
        var types = new Dictionary<int, Allowance>();
        foreach (var decision in modules)
        {
            if (decision.Module is not { TypeId: >= 0 } module) continue;
            ref readonly var type = ref data.Type(module.TypeId);
            Track(data, type, MaxGroupFitted, type.GroupId, groups);
            Track(data, type, MaxTypeFitted, type.TypeId, types);
        }

        // Track potential domains, including peers before their declarer, without activating its limit.
        // Most fits declare no count limits. Avoid the second traversal for that common case.
        if (groups.Count == 0 && types.Count == 0) return;
        for (var i = 0; i < modules.Length; i++)
        {
            var decision = modules[i];
            if (decision.Module is not { TypeId: >= 0 } module) continue;
            ref readonly var type = ref data.Type(module.TypeId);
            var group = Propose(data, type, MaxGroupFitted, type.GroupId, groups);
            var identical = Propose(data, type, MaxTypeFitted, type.TypeId, types);
            // Check both independently. Rejection commits neither counts nor the candidate's declarations.
            var admitted = Within(group, type.GroupId, "MODULE_GROUP_LIMIT", "group",
                module, decision.Issues);
            admitted &= Within(identical, type.TypeId, "MODULE_TYPE_LIMIT", "type",
                module, decision.Issues);
            if (!admitted)
            {
                modules[i] = decision with { Module = null };
                continue;
            }
            if (groups.ContainsKey(type.GroupId)) groups[type.GroupId] = group;
            if (types.ContainsKey(type.TypeId)) types[type.TypeId] = identical;
        }
    }

    private readonly record struct Allowance(int Fitted, double? Limit);

    private static double? Declaration(StaticData data, in TypeRow type, int attribute)
        => data.TryGetTypeAttribute(type, attribute, out var value) && value > 0 ? value : null;

    private static void Track(StaticData data, in TypeRow type, int attribute, int key,
        Dictionary<int, Allowance> allowances)
    {
        // This scan selects counters only. No limit exists until its declaring module is retained.
        if (Declaration(data, type, attribute) is not null) allowances.TryAdd(key, default);
    }

    private static Allowance Propose(StaticData data, in TypeRow type, int attribute, int key,
        Dictionary<int, Allowance> allowances)
    {
        if (!allowances.TryGetValue(key, out var previous)) return default;
        var limit = previous.Limit;
        if (Declaration(data, type, attribute) is { } declaration)
            limit = limit is { } retained ? Math.Min(retained, declaration) : declaration;
        return new(previous.Fitted + 1, limit);
    }

    private static bool Within(Allowance allowance, int key, string code, string kind,
        FitModule module, List<FitIssue> issues)
    {
        if (allowance.Limit is not { } limit || allowance.Fitted <= limit) return true;
        issues.Add(new(IssueSeverity.Error, code, FitInput.Path(module),
            FormattableString.Invariant($"module {module.TypeId}: {kind} {key}, ")
                + FormattableString.Invariant($"fitted {allowance.Fitted}, limit {limit}")));
        return false;
    }
}
