using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>Automatic decision #295: select only admitted group1698/default6651 modules
    /// loaded with Nanite Repair Paste. Source84 is unfueled in every fitted state, regardless
    /// of whether the active repair action is enabled. Ordinary skill/hull/overload modifiers
    /// still apply. Neither observed values nor compiler edges determine this policy.</summary>
    private IEnumerable<FitItem> AncillaryArmorSources(CompiledFit fit)
    {
        const int RemoteAncillaryArmor = 1698, RepairEffect = 6651, PasteGroup = 916;
        foreach (var module in fit.Items)
        {
            if (module.Kind != ItemKind.Module || module.GroupId != RemoteAncillaryArmor
                || module.Other < 0) continue;
            var charge = fit.Items[module.Other];
            if (charge.Kind != ItemKind.Charge || charge.GroupId != PasteGroup) continue;
            foreach (var effect in data.TypeEffects(data.Type(module.TypeId)))
            {
                if (effect.EffectId != RepairEffect || !effect.IsDefault) continue;
                yield return module;
                break;
            }
        }
    }

    /// <summary>Adopt the captured Pyfa raw source amount without normalizing either engine.
    /// Legacy's loaded-source value is incompatible with this meaning, not a verdict about
    /// its fueled payload magnitude. Keep every raw observation in diagnostics and agreement.
    /// A missing applicable Pyfa observation is counted once per admitted target, even if
    /// legacy or both captures lack it; legacy cannot supply a replacement answer.</summary>
    private void JudgeAncillaryArmorSource(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "84";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("pyfa", out var expected);
        var authority = hasExpected ? "pyfa" : "missing pyfa";
        var legacyMeaning = values.ContainsKey("legacy")
            ? "legacy loaded-source observation incompatible with unfueled source84 meaning"
            : "legacy observation missing";
        var detail = $"{path} {cluster}: {result} {shown}; auto-decision #295 authority={authority}; "
            + legacyMeaning + " (not a fueled payload verdict)";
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
