using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Data;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

public enum IssueSeverity : byte { Warning, Error }

/// <summary>A fitting problem. Errors mean an item could not be fitted; warnings still compute.
/// All issues are reported together; there is no "first error".</summary>
public sealed record FitIssue(IssueSeverity Severity, string Code, string? Path, string Message)
{
    internal static FitIssue Unsupported(FitItem item, string what)
        => new(IssueSeverity.Warning, "UNSUPPORTED", item.Path, what);

    internal static FitIssue RigSize(string path, int hull, double hullSize, int rig, double rigSize)
        => new(IssueSeverity.Error, "RIG_SIZE_MISMATCH", path,
            FormattableString.Invariant($"rig {rig}: size {rigSize}, hull {hull}: size {hullSize}"));

    internal static FitIssue ChargeGroup(string path, int module, int charge, int group)
        => new(IssueSeverity.Error, "CHARGE_GROUP_MISMATCH", path,
            FormattableString.Invariant($"module {module} does not support charge {charge}: group {group}"));

    internal static FitIssue ChargeSize(string path, int module, double moduleSize, int charge, double chargeSize)
        => new(IssueSeverity.Error, "CHARGE_SIZE_MISMATCH", path,
            FormattableString.Invariant($"charge {charge}: size {chargeSize}, module {module}: size {moduleSize}"));

    /// <summary>Keep identity and both levels in the existing message field without changing the issue shape.</summary>
    internal static FitIssue MissingSkill(FitItem item, SkillRequirement requirement, string name, int actual)
        => new(IssueSeverity.Warning, "SKILL_REQUIREMENT", item.Path,
            FormattableString.Invariant($"skill {requirement.SkillTypeId} ({name}): ") +
                FormattableString.Invariant($"required level {requirement.Level}, actual level {actual}"));
}

/// <summary>Final attributes per item path, derived stats, and issues.</summary>
public sealed class FitResult
{
    private FitResult(Dictionary<string, Dictionary<int, double>> items, Dictionary<string, double> stats,
        List<FitIssue> issues)
    {
        Items = items; Stats = stats; Issues = issues;
    }

    public IReadOnlyDictionary<string, Dictionary<int, double>> Items { get; }
    public IReadOnlyDictionary<string, double> Stats { get; }
    public IReadOnlyList<FitIssue> Issues { get; }

    public double Attribute(string path, int attribute) => Items[path][attribute];

    internal static FitResult From(CompiledFit fit)
    {
        var issues = new List<FitIssue>(fit.Issues);
        var items = new Dictionary<string, Dictionary<int, double>>(StringComparer.Ordinal);
        if (fit.Program is null)
            return new(items, new(StringComparer.Ordinal) { ["dps.total"] = 0, ["volley.total"] = 0 }, issues);
        var state = new AttributeState(fit.Program);
        fit.InitializeGuards(state);
        foreach (var item in fit.Items)
            if (item.Path is not null) items[item.Path] = [];
        foreach (var (key, slot) in fit.Slots.OrderBy(kv => kv.Value))
        {
            var item = fit.Items[key.Item];
            if (item.Path is null) continue;
            var fault = state.FaultOf(slot);
            if (fault == AttributeFault.None) items[item.Path][key.Attribute] = state.Get(slot);
            else issues.Add(new(IssueSeverity.Warning, "ATTRIBUTE_FAULT", item.Path,
                $"attribute {key.Attribute}: {fault}"));
        }
        var stats = FitStats.Compute(fit, items, issues);
        FitStats.CheckResources(fit, items, issues);
        return new(items, stats, issues);
    }
}
