using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial record ReferenceExclusions
{
    /// <summary>Automatic decision #180, encoded by #270: the two independent SDE 5460 selectors
    /// both reach integrated analyzers. Pyfa's OR selector applies only one bonus; adopt frozen legacy
    /// for fitted virus strength only. Single-skill controls and hacking runtime remain independent.
    /// Match admitted source/target identities and SDE metadata, never engine values or compiler edges:
    /// a missing edge must fail against the adopted capture instead of restoring the dispute.
    /// A missing legacy value remains a reference gap, not a generated replacement answer.</summary>
    private static void ExcludeIntegratedAnalyzerStrength(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int Effect = 5460, Bonus = 1918, Strength = 1910;
        const int Archaeology = 13278, Hacking = 21718, AnalyzerGroup = 538;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        foreach (var typeEffect in data.TypeEffects(data.Type(hull.TypeId)))
        {
            if (typeEffect.EffectId != Effect) continue;
            var effect = data.Effect(Effect);
            if (effect.Category != EffectCategory.Passive) continue;
            var archaeology = false;
            var hacking = false;
            foreach (var modifier in data.Modifiers(effect))
            {
                if (modifier.Func != ModifierFunc.LocationRequiredSkillModifier
                    || modifier.Domain != ModifierDomain.Ship
                    || modifier.Operation != (int)ModifierOperation.ModAdd
                    || modifier.ModifyingAttributeId != Bonus || modifier.ModifiedAttributeId != Strength)
                    continue;
                archaeology |= modifier.Filter == Archaeology;
                hacking |= modifier.Filter == Hacking;
            }
            if (!archaeology || !hacking) continue;
            foreach (var module in fit.Items)
            {
                if (module.Kind != ItemKind.Module || module.GroupId != AnalyzerGroup
                    || !module.Skills.Contains(Archaeology) || !module.Skills.Contains(Hacking)) continue;
                // The bonus is passive, so online/active source controls share the same scope.
                // Do not exclude coherence, access difficulty, duration, hull bonuses or statistics.
                attributes.Add(new(module.Index, Strength));
            }
        }
    }
}
