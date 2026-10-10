using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>#304 applies the existing unrounded fitting-value decision (#186) only to CPU50
    /// reached by the passive Upwell medium-launcher hull bonus. Match admitted items and the
    /// declared group channel, never compiler edges, captured numbers or module activation state.
    /// The independent power30 channel and all other CPU comparisons keep their existing rules.</summary>
    private IReadOnlyList<FitItem> MediumLauncherCpuSources(CompiledFit fit)
    {
        const int Effect = 12127, Source = 5705, Cpu = 50;
        var modules = new List<FitItem>();
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        foreach (var typeEffect in data.TypeEffects(data.Type(hull.TypeId)))
        {
            if (typeEffect.EffectId != Effect) continue;
            var effect = data.Effect(Effect);
            if (effect.Category != EffectCategory.Passive) continue;
            foreach (var module in fit.Items)
                if (module.Kind == ItemKind.Module && HasCpuChannel(module.GroupId)) modules.Add(module);
        }
        return modules;

        bool HasCpuChannel(int group)
        {
            foreach (var modifier in data.Modifiers(data.Effect(Effect)))
                if (modifier.Func == ModifierFunc.LocationGroupModifier
                    && modifier.Domain == ModifierDomain.Ship && modifier.Filter == group
                    && modifier.Operation == (int)ModifierOperation.PreMultiply
                    && modifier.ModifyingAttributeId == Source && modifier.ModifiedAttributeId == Cpu)
                    return true;
            return false;
        }
    }

    /// <summary>Retain both raw observations, but use the captured unrounded legacy CPU as authority.
    /// Pyfa rounds fitting values to two decimals, including half-cent presentation boundaries.
    /// Missing legacy is one applicable gap per admitted target, not a rounded/synthetic fallback.
    /// Per-engine agreement still records disagreement; incorrect or missing engine output still fails.</summary>
    private void JudgeMediumLauncherCpu(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "50";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("legacy", out var expected);
        var authority = hasExpected ? "legacy" : "missing legacy";
        var detail = $"{path} {cluster}: {result} {shown}; existing fitting decision #186 / #304 "
            + $"authority={authority}; Pyfa two-decimal CPU presentation";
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
