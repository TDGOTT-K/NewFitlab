using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>Automatic decision #345 selects only Claw's passive4464 ship460-to-turret51
    /// channel. The hull skill bonus is exempt from equipment stacking ranks. Select admitted
    /// targets from the declared SDE channel, never compiler edges, state or captured numbers.</summary>
    private IEnumerable<FitItem> ClawCycleTargets(CompiledFit fit)
    {
        const int Hull = 11196, Effect = 4464, Source = 460, Cycle = 51, Skill = 3302;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        if (hull.TypeId != Hull) yield break;
        foreach (var typeEffect in data.TypeEffects(data.Type(hull.TypeId)))
        {
            if (typeEffect.EffectId != Effect) continue;
            var effect = data.Effect(Effect);
            if (effect.Category != EffectCategory.Passive) continue;
            foreach (var modifier in data.Modifiers(effect))
            {
                if (modifier.Func != ModifierFunc.LocationRequiredSkillModifier
                    || modifier.Domain != ModifierDomain.Ship || modifier.Filter != Skill
                    || modifier.Operation != (int)ModifierOperation.PostPercent
                    || modifier.ModifyingAttributeId != Source || modifier.ModifiedAttributeId != Cycle) continue;
                foreach (var module in fit.Items)
                    if (module.Kind == ItemKind.Module && module.Skills.Contains(Skill)) yield return module;
                yield break;
            }
        }
    }

    /// <summary>Keep both raw cycle observations and per-source agreement visible; only captured
    /// legacy supplies the authoritative number. Missing legacy is one gap per admitted target,
    /// not a Pyfa fallback. Wrong or missing engine output still fails against available authority.</summary>
    private void JudgeClawCycle(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "51";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("legacy", out var expected);
        var authority = hasExpected ? "legacy" : "missing legacy";
        var detail = $"{path} {cluster}: {result} {shown}; auto-decision #345 authority={authority}; "
            + "Claw4464 hull ROF is stacking-exempt; Pyfa equipment-rank shift is known wrong";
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
