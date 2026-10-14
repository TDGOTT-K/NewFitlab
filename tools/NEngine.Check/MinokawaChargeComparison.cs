using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial class Comparer
{
    /// <summary>#574 adjudicates only Minokawa / Caldari Carrier V / Cap Booster 3200
    /// in an online or active Capital Ancillary Remote Shield Booster. Select admitted
    /// identities and the pinned SDE channel, never observed numbers or compiled edges.
    /// Other hulls, charges, modules, skill levels and states retain ordinary comparison.</summary>
    private IEnumerable<FitItem> MinokawaChargeTargets(CompiledFit fit)
    {
        var hull = fit.Items.Single(i => i.Kind == ItemKind.Hull);
        if (hull.TypeId != 37605) yield break;
        var carrier = fit.Items.Single(i => i.Kind == ItemKind.Skill && i.TypeId == 24312);
        if (carrier.SkillLevel != 5) yield break;
        const int Effect = 12835;
        foreach (var typeEffect in data.TypeEffects(data.Type(hull.TypeId)))
        {
            if (typeEffect.EffectId != Effect) continue;
            var effect = data.Effect(Effect);
            if (effect.Category != EffectCategory.Passive) continue;
            foreach (var modifier in data.Modifiers(effect))
            {
                if (modifier.Func != ModifierFunc.LocationGroupModifier
                    || modifier.Domain != ModifierDomain.Ship || modifier.Filter != 87
                    || modifier.Operation != (int)ModifierOperation.PostPercent
                    || modifier.ModifiedAttributeId != 67 || modifier.ModifyingAttributeId != 6113) continue;
                foreach (var module in fit.Items)
                {
                    if (module.Kind != ItemKind.Module || module.TypeId != 41483 || module.GroupId != 1697
                        || module.State is not (ModuleState.Online or ModuleState.Active)
                        || module.Other < 0) continue;
                    var charge = fit.Items[module.Other];
                    if (charge.Kind == ItemKind.Charge && charge.TypeId == 41489 && charge.GroupId == 87
                        && charge.Other == module.Index) yield return charge;
                }
                yield break;
            }
        }
    }

    /// <summary>Read the captured Pyfa answer, not the SDE formula or an engine-derived substitute.
    /// Preserve legacy's raw observation in diagnostics and agreement. A missing applicable Pyfa
    /// value counts once even if both captures omit it; legacy cannot fill the authority gap.
    /// Wrong or missing engine output still fails under the unchanged attribute67 tolerance.</summary>
    private void JudgeMinokawaCharge(string cluster, string path, Dictionary<string, double> values,
        double? actual, string? missingKind, ItemAttribute? target, List<Finding> mismatches,
        List<Finding> adjudications, Dictionary<string, (int Agree, int Total)> agreement, ref int gaps)
    {
        const string Attribute = "67";
        var shown = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}"));
        var result = actual is { } value ? $"ours={value}" : $"ours=missing ({missingKind})";
        var hasExpected = values.TryGetValue("pyfa", out var expected);
        var authority = hasExpected ? "pyfa" : "missing pyfa";
        var detail = $"{path} {cluster}: {result} {shown}; auto-decision #574 authority={authority}; "
            + "legacy12835 misses mounted group87 charge (not repair or capacitor delivery)";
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
