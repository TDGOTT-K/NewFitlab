using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>Automatic decision #352 covers only the passive8133 fitted-source channel.
    /// Pyfa instead applies a cloaked ship-speed bonus, leaving module306 at its base value.
    /// Select from admitted identities and the SDE declaration, never edges, values or state.</summary>
    private IEnumerable<FitItem> CloakVelocityTargets(CompiledFit fit)
    {
        const int Effect = 8133, Source = 460, Velocity = 306, Skill = 11579;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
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
                    || modifier.ModifyingAttributeId != Source || modifier.ModifiedAttributeId != Velocity) continue;
                foreach (var module in fit.Items)
                    if (module.Kind == ItemKind.Module && module.Skills.Contains(Skill)) yield return module;
                yield break;
            }
        }
    }

    /// <summary>Legacy alone implements the declared fitted module306 channel (12.1(3)).
    /// Preserve raw observations and agreement; no ship-speed or runtime verdict follows.
    /// Missing legacy remains one gap per target, including when both captures omit306.
    /// Wrong or missing engine output must still fail against available captured authority.</summary>
    private void JudgeCloakVelocity(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "306";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("legacy", out var expected);
        var authority = hasExpected ? "legacy" : "missing legacy";
        var detail = $"{path} {cluster}: {result} {shown}; auto-decision #352 authority={authority}; "
            + "passive8133 fitted module306; Pyfa only implements cloaked ship speed";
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
