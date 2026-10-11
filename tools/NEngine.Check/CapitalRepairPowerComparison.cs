using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>#346 applies the existing unrounded fitting decision only to power30 targets of
    /// passive drawbackCapRepPGNeed5268. Resolve admitted sources and the declared required-skill
    /// channel independently of compiled edges, captured values and module activation state.
    /// Other power/CPU values, the rig source1138 and aggregate statistics retain their rules.</summary>
    private IReadOnlyList<FitItem> CapitalRepairPowerTargets(CompiledFit fit)
    {
        const int Effect = 5268, Skill = 21803, Source = 1138, Power = 30;
        var targets = new List<FitItem>();
        var effect = data.Effect(Effect);
        if (effect.Category != EffectCategory.Passive) return targets;
        var hasChannel = false;
        foreach (var modifier in data.Modifiers(effect))
            if (modifier.Func == ModifierFunc.LocationRequiredSkillModifier
                && modifier.Domain == ModifierDomain.Ship && modifier.Filter == Skill
                && modifier.Operation == (int)ModifierOperation.PostPercent
                && modifier.ModifyingAttributeId == Source && modifier.ModifiedAttributeId == Power)
                hasChannel = true;
        if (!hasChannel) return targets;
        var hasSource = false;
        foreach (var source in fit.Items)
        {
            if (source.Kind != ItemKind.Module) continue;
            foreach (var typeEffect in data.TypeEffects(data.Type(source.TypeId)))
                if (typeEffect.EffectId == Effect) hasSource = true;
        }
        if (!hasSource) return targets;
        foreach (var module in fit.Items)
            if (module.Kind == ItemKind.Module && module.Skills.Contains(Skill)) targets.Add(module);
        return targets;
    }

    /// <summary>Use captured legacy power without rounding it or synthesizing an answer. Keep raw
    /// Pyfa observations in diagnostics and per-source agreement, even at half-cent boundaries.
    /// Missing legacy reference/item/value counts once per selected target as an authority gap.
    /// The engine must still supply the adopted value; a missing or incorrect output fails.</summary>
    private void JudgeCapitalRepairPower(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "30";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("legacy", out var expected);
        var authority = hasExpected ? "legacy" : "missing legacy";
        var detail = $"{path} {cluster}: {result} {shown}; existing fitting decision #186 / #346 "
            + $"authority={authority}; Pyfa two-decimal capital-repair power presentation";
        adjudications.Add(new(cluster, detail, target));
        foreach (var (source, raw) in values)
        {
            var (agree, total) = agreement[source];
            var same = actual is { } found && tolerance.Close(Attribute, raw, found) ? 1 : 0;
            agreement[source] = (agree + same, total + 1);
        }
        if (!hasExpected)
        {
            gaps++;
            return;
        }
        if (actual is not { } number || !tolerance.Close(Attribute, expected, number))
            mismatches.Add(new(cluster, detail, target));
    }
}
