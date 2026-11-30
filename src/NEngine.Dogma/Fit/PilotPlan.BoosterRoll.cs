using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NEngine.Kernel.Admission;

namespace NEngine.Dogma.Fit;

public sealed record PilotPlanEffectRoll(int EffectId, double Probability, double Sample, bool Applied);

public sealed record PilotPlanBoosterDose(PilotPlanSlot Item, double DurationSeconds,
    IReadOnlyList<PilotPlanEffectRoll> Rolls, int[] AppliedEffectIds);

public sealed record PilotPlanBoosterRoll(string PrerequisiteStatus, IReadOnlyList<PilotPlanBoosterDose> Doses);

public sealed partial class PilotPlan
{
    public const string BoosterRuleVersion = "independent-booster-plan-v1";
    public const string BoosterRandomVersion = "sha256-canonical-v1";
    private const string SampleRule = "eve-booster-consumption-v1";
    private const int DurationAttribute = 330;

    /// <summary>
    /// Rolls independent doses for an admitted ordered draft. A non-null target must be a booster in the draft.
    /// Existing side-effect choices do not participate in dose evaluation.
    /// </summary>
    public PilotPlanBoosterRoll? RollBoosters(IReadOnlyList<PilotPlanSlot> draft, SkillProfile profile,
        PilotPlanSlot? target, ulong seed, out string? unavailableReason)
    {
        var boosters = draft.Where(row => row.Kind == PilotPlanKind.Booster).ToArray();
        unavailableReason = "noBooster";
        if (boosters.Length == 0) return null;

        var unselected = boosters.ToDictionary(row => row.TypeId, _ => Array.Empty<int>());
        var full = Analyze(draft, profile, null, unselected);
        unavailableReason = "planNotAdmitted";
        if (full.Coverage.AdmittedSlots != draft.Count) return null;

        var roster = target is null ? draft
            : draft.Where(row => row.Kind == PilotPlanKind.Implant || row == target).ToArray();
        var doses = new List<PilotPlanBoosterDose>();
        unavailableReason = "projectionUnavailable";
        foreach (var booster in boosters)
        {
            if (target is not null && booster != target) continue;
            var dose = AssessDose(roster, profile, booster, unselected, seed);
            if (dose is null) return null;
            doses.Add(dose);
        }

        unavailableReason = null;
        return new(full.PrerequisiteStatus, doses);
    }

    private PilotPlanBoosterDose? AssessDose(IReadOnlyList<PilotPlanSlot> roster, SkillProfile profile,
        PilotPlanSlot booster, IReadOnlyDictionary<int, int[]> unselected, ulong seed)
    {
        var catalog = PilotPlanBoosterEffects.Describe(data, booster.Slot, booster.TypeId);
        if (catalog.UnavailableReason is not null || catalog.Effects.Count > 32
            || !data.TryGetAttribute(DurationAttribute, out var durationDefinition)
            || durationDefinition.UnitId != 101)
            return null;

        // The roll graph uses unselected targets, as in the frozen pilot-only reference.
        var readings = Analyze(roster, profile, booster, unselected).Selected!.Readings;
        if (!readings.TryGetValue(DurationAttribute, out var duration) || duration.Value is not > 0
            || !double.IsFinite(duration.Value.Value))
            return null;

        var rolls = new List<PilotPlanEffectRoll>();
        foreach (var effect in catalog.Effects)
        {
            if (!readings.TryGetValue(effect.ChanceAttributeId, out var chance)
                || chance.Value is not (>= 0 and <= 1))
                return null;
            rolls.Add(Sample(seed, booster, effect.EffectId, chance.Value.Value));
        }
        return new(booster, duration.Value.Value / 1000, rolls,
            rolls.Where(roll => roll.Applied).Select(roll => roll.EffectId).ToArray());
    }

    private static PilotPlanEffectRoll Sample(ulong seed, PilotPlanSlot item, int effectId, double probability)
    {
        var sample = SampleKeyCompiler.Compile([
            new("version", Text: BoosterRandomVersion), new("seed", Unsigned: seed),
            new("source", Text: FormattableString.Invariant($"booster.boosters-{item.Slot}")),
            new("ability", Text: item.TypeId.ToString(CultureInfo.InvariantCulture)),
            new("rule", Text: FormattableString.Invariant($"{SampleRule}.{effectId}")),
            new("target", Text: "pilot"),
        ], "ordinal").Sample(0);
        return new(effectId, probability, sample, sample < probability);
    }
}
