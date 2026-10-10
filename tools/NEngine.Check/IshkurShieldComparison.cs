using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>Automatic decision #303: the admitted Ishkur passive4898 channel reaches owned
    /// Drones3436 items. Select from immutable SDE and admitted identities, not compiled edges,
    /// deployment, fitted values or reference disagreement. No other HP channel is adjudicated.</summary>
    private IEnumerable<FitItem> IshkurShieldTargets(CompiledFit fit)
    {
        var hull = fit.Items.Single(i => i.Kind == ItemKind.Hull);
        if (hull.TypeId != 12042) yield break;
        foreach (var typeEffect in data.TypeEffects(data.Type(hull.TypeId)))
        {
            if (typeEffect.EffectId != 4898) continue;
            var effect = data.Effect(4898);
            if (effect.Category != EffectCategory.Passive) continue;
            foreach (var modifier in data.Modifiers(effect))
            {
                if (modifier.Func != ModifierFunc.OwnerRequiredSkillModifier
                    || modifier.Domain != ModifierDomain.Char || modifier.Filter != 3436
                    || modifier.Operation != (int)ModifierOperation.ModAdd
                    || modifier.ModifiedAttributeId != 263 || modifier.ModifyingAttributeId != 586) continue;
                foreach (var drone in fit.Items)
                    if (drone.Kind == ItemKind.Drone && drone.Owned && drone.Skills.Contains(3436))
                        yield return drone;
                yield break;
            }
        }
    }

    /// <summary>Keep both captured observations visible, including legacy's known additive error.
    /// Only captured Pyfa supplies the numerical answer. An absent applicable authority is one gap,
    /// whether its value, item, reference or both references are missing; never use legacy as fallback.
    /// A wrong or absent engine output still fails against available Pyfa evidence.</summary>
    private void JudgeIshkurShield(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "263";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("pyfa", out var expected);
        var authority = hasExpected ? "pyfa" : "missing pyfa";
        var legacyMeaning = values.ContainsKey("legacy")
            ? "legacy additive shield bonus is known wrong"
            : "legacy observation missing";
        var detail = $"{path} {cluster}: {result} {shown}; auto-decision #303 authority={authority}; "
            + legacyMeaning;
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
