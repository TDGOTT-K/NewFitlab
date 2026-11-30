using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Data;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

public enum PilotPlanKind { Implant, Booster }

public sealed record PilotPlanSlot(PilotPlanKind Kind, int Slot, int TypeId)
{
    internal string Path => FormattableString.Invariant(
        $"{(Kind == PilotPlanKind.Implant ? "implant" : "booster")}:{Slot}");
}

public sealed record PilotPlanRequirement(PilotPlanSlot Item, int SkillTypeId, int RequiredLevel, int ActualLevel)
{
    public bool Met => ActualLevel >= RequiredLevel;
}

public sealed record PilotPlanReading(double? Value, string? UnavailableReason);

public sealed record PilotPlanSelection(PilotPlanSlot Item, string? UnavailableReason,
    IReadOnlyDictionary<int, PilotPlanReading> Readings);

public sealed record PilotPlanCoverage(string Status, int RequestedSlots, int AdmittedSlots, int EvaluatedSlots);

public sealed record PilotPlanResult(PilotPlanCoverage Coverage, string PrerequisiteStatus,
    IReadOnlyList<PilotPlanRequirement> Prerequisites, IReadOnlyList<FitIssue> Issues, PilotPlanSelection? Selected);

/// <summary>Evaluates an admitted ordered pilot draft, with no hull or live consumption.</summary>
public sealed partial class PilotPlan(StaticData data)
{
    private readonly SkillRequirementMetadata metadata = new(data);

    public PilotPlanResult Analyze(IReadOnlyList<PilotPlanSlot> draft, SkillProfile profile, PilotPlanSlot? selected)
        => Analyze(draft, profile, selected, null);

    public PilotPlanResult Analyze(IReadOnlyList<PilotPlanSlot> draft, SkillProfile profile, PilotPlanSlot? selected,
        IReadOnlyDictionary<int, int[]>? boosterSelections)
    {
        var issues = new List<FitIssue>();
        var prerequisites = new List<PilotPlanRequirement>();
        var admitted = new List<PilotPlanSlot>();
        var requirementsComplete = true;
        foreach (var row in draft)
        {
            if (!Admit(row, issues))
            {
                requirementsComplete = false;
                continue;
            }
            admitted.Add(row);
            requirementsComplete &= CheckRequirements(row, profile, prerequisites, issues);
        }

        var prerequisiteStatus = prerequisites.Any(r => !r.Met) ? "unsatisfied"
            : requirementsComplete ? "satisfied" : "unknown";
        var measurements = new List<PilotPlanSelection>();
        if (admitted.Count > 0)
        {
            var readings = PilotPlanProgram.Build(data, admitted, profile, issues, boosterSelections);
            foreach (var (row, index) in admitted.Select((row, index) => (row, index)))
                measurements.Add(Measure(row, index + 1, readings, issues));
        }
        var evaluated = measurements.Count(row => row.Readings.Values.Any(r => r.Value is not null));
        var complete = evaluated == draft.Count &&
            measurements.All(row => row.Readings.Values.All(r => r.Value is not null));
        var status = complete ? "complete" : evaluated > 0 ? "partial" : "unavailable";
        var focus = selected is null ? null : measurements.Find(row => row.Item == selected)
            ?? new PilotPlanSelection(selected, "slotNotAdmitted", new SortedDictionary<int, PilotPlanReading>());
        return new(new(status, draft.Count, admitted.Count, evaluated), prerequisiteStatus,
            prerequisites, issues, focus);
    }

    private bool Admit(PilotPlanSlot item, List<FitIssue> issues)
    {
        if (!data.TryGetType(item.TypeId, out _))
        {
            issues.Add(new(IssueSeverity.Error, "PLAN_UNKNOWN_TYPE", item.Path,
                FormattableString.Invariant($"Unknown item type {item.TypeId}.")));
            return false;
        }
        var slot = item.Kind == PilotPlanKind.Implant
            ? FitImplantSlots.DeclaredSlot(data, item.TypeId) : FitBoosterSlots.DeclaredSlot(data, item.TypeId);
        if (slot != 0 && slot == item.Slot) return true;
        issues.Add(slot == 0
            ? new(IssueSeverity.Error, "PLAN_UNSUPPORTED_TYPE", item.Path,
                FormattableString.Invariant($"Type {item.TypeId} has no supported {item.Kind} slot declaration."))
            : new(IssueSeverity.Error, "PLAN_SLOT_MISMATCH", item.Path,
                FormattableString.Invariant($"Type {item.TypeId} declares slot {slot}, requested {item.Slot}.")));
        return false;
    }

    private bool CheckRequirements(PilotPlanSlot row, SkillProfile profile,
        List<PilotPlanRequirement> prerequisites, List<FitIssue> issues)
    {
        var diagnostics = new List<SkillPrerequisiteUnavailable>();
        foreach (var requirement in metadata.ReadDirect(data.Type(row.TypeId), diagnostics))
        {
            var actual = profile.Level(requirement.SkillTypeId);
            prerequisites.Add(new(row, requirement.SkillTypeId, requirement.Level, actual));
            if (actual >= requirement.Level) continue;
            issues.Add(new(IssueSeverity.Warning, "PLAN_SKILL_REQUIREMENT", row.Path,
                FormattableString.Invariant(
                    $"Skill {requirement.SkillTypeId} requires level {requirement.Level}, captured level {actual}.")));
        }
        foreach (var diagnostic in diagnostics)
            issues.Add(new(IssueSeverity.Warning, "PLAN_PREREQUISITE_UNAVAILABLE", row.Path,
                FormattableString.Invariant(
                    $"Direct requirement declaration {diagnostic.Slot}: {diagnostic.Reason}.")));
        return diagnostics.Count == 0;
    }

    private PilotPlanSelection Measure(PilotPlanSlot row, int index, PilotPlanProgram? program, List<FitIssue> issues)
    {
        var readings = new SortedDictionary<int, PilotPlanReading>();
        foreach (var attribute in data.TypeAttributes(data.Type(row.TypeId)))
        {
            var reading = program?.Read(new(index, attribute.AttributeId)) ?? new(null, "planProjectionUnavailable");
            readings.Add(attribute.AttributeId, reading);
            if (program is not null && reading.UnavailableReason is { } reason)
                issues.Add(new(IssueSeverity.Warning, "PLAN_ATTRIBUTE_UNAVAILABLE", row.Path,
                    FormattableString.Invariant($"Attribute {attribute.AttributeId}: {reason}.")));
        }
        return new(row, program is null ? "planProjectionUnavailable" : null, readings);
    }
}
