using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>#350 adopts only the Covert Jump Portal Generator's declared module source3321.
    /// Pyfa8467 incorrectly forces it from a nonexistent charge. SDE copies this source to the hull,
    /// never back to the module. Selection uses admitted identity/declarations, not edges or values.
    /// Source storage is independent of activation; hull targets and other conduit classes stay judged.</summary>
    private IReadOnlyList<FitItem> ConduitSelectorSources(CompiledFit fit)
    {
        const int Portal = 28652, Effect = 8467, Selector = 3321;
        var sources = new List<FitItem>();
        var effect = data.Effect(Effect);
        if (effect.Category != EffectCategory.Online) return sources;
        var hasChannel = false;
        foreach (var modifier in data.Modifiers(effect))
            if (modifier.Func == ModifierFunc.ItemModifier && modifier.Domain == ModifierDomain.Ship
                && modifier.Operation == (int)ModifierOperation.PostAssign
                && modifier.ModifyingAttributeId == Selector && modifier.ModifiedAttributeId == Selector)
                hasChannel = true;
        if (!hasChannel) return sources;
        foreach (var module in fit.Items)
        {
            if (module.Kind != ItemKind.Module || module.TypeId != Portal || module.Other >= 0) continue;
            var type = data.Type(module.TypeId);
            if (!data.TryGetTypeAttribute(type, Selector, out _)) continue;
            foreach (var typeEffect in data.TypeEffects(type))
                if (typeEffect.EffectId == Effect)
                {
                    sources.Add(module);
                    break;
                }
        }
        return sources;
    }

    /// <summary>Use only captured legacy module3321; no hardcoded selector or SDE-derived answer.
    /// Keep both raw values in diagnostics/agreement. An absent authority counts once per selected
    /// source even if neither reference observes it. Incorrect or missing engine output still fails.</summary>
    private void JudgeConduitSelector(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "3321";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("legacy", out var expected);
        var authority = hasExpected ? "legacy" : "missing legacy";
        var detail = $"{path} {cluster}: {result} {shown}; automatic decision #350 authority={authority}; "
            + "Pyfa8467 reads absent charge instead of declared module selector";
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
