using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>#349 selects only offline loaded conventional turret54 reached by passive charge596.
    /// Use admitted identities and the pinned SDE channel, never compiled edges or captured numbers.
    /// Other attributes, states, charge classes and reference exclusions retain their existing verdicts.</summary>
    private IReadOnlyList<FitItem> OfflineTurretRangeTargets(CompiledFit fit)
    {
        const int Effect = 596;
        var targets = new List<FitItem>();
        var effect = data.Effect(Effect);
        if (effect.Category != EffectCategory.Passive) return targets;
        var hasChannel = false;
        foreach (var modifier in data.Modifiers(effect))
            if (modifier.Func == ModifierFunc.ItemModifier && modifier.Domain == ModifierDomain.Other
                && modifier.Operation == (int)ModifierOperation.PreMultiply
                && modifier.ModifyingAttributeId == 120 && modifier.ModifiedAttributeId == 54)
                hasChannel = true;
        if (!hasChannel) return targets;
        foreach (var module in fit.Items)
        {
            if (module.Kind != ItemKind.Module || module.State != ModuleState.Offline
                || module.GroupId is not (53 or 55 or 74) || module.Other < 0) continue;
            var charge = fit.Items[module.Other];
            if (charge.Kind != ItemKind.Charge || charge.CategoryId != 8 || charge.Other != module.Index) continue;
            if (!data.TryGetTypeAttribute(data.Type(module.TypeId), 54, out _)) continue;
            foreach (var typeEffect in data.TypeEffects(data.Type(charge.TypeId)))
                if (typeEffect.EffectId == Effect)
                {
                    targets.Add(module);
                    break;
                }
        }
        return targets;
    }

    /// <summary>Only captured Pyfa supplies the authority; neither SDE nor engine output fills a gap.
    /// Preserve raw per-source agreement and diagnostics. Wrong/missing output still fails, and a
    /// missing authority counts once even if both references omit the admitted target.</summary>
    private void JudgeOfflineTurretRange(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "54";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("pyfa", out var expected);
        var authority = hasExpected ? "pyfa" : "missing pyfa";
        var detail = $"{path} {cluster}: {result} {shown}; user decision #349 authority={authority}; "
            + "offline parent suppresses passive charge596 range multiplier";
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
