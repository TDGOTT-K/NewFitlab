using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial record ReferenceExclusions
{
    /// <summary>Automatic decision #278: Pyfa's skill6807 writes buffDuration2535 and
    /// duration73, but omits the explicit SDE panicDuration2788 channel. Adopt frozen legacy
    /// only for modules reached by that admitted passive required-skill selector.
    /// Metadata selects the policy independently of compiled edges and observed values;
    /// a broken skill edge must fail, while an absent legacy answer remains a counted gap.
    /// This is a fitted source value, not PANIC activation or recipient runtime behavior.</summary>
    private static void ExcludeUnmodeledPanicDuration(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int CoreOperation = 44067, SkillEffect = 6807, DurationBonus = 66, PanicDuration = 2788;
        foreach (var skill in fit.Items)
        {
            if (skill.Kind != ItemKind.Skill || skill.TypeId != CoreOperation || skill.SkillLevel <= 0) continue;
            if (!HasPanicDurationChannel(skill)) continue;
            foreach (var module in fit.Items)
            {
                if (module.Kind != ItemKind.Module || !module.InHull
                    || !module.Skills.Contains(CoreOperation)) continue;
                // The passive skill reaches offline as well as online fitted modules.
                // No module activation state or runtime effect6719 selects this policy.
                attributes.Add(new(module.Index, PanicDuration));
            }
            return;
        }

        bool HasPanicDurationChannel(FitItem source)
        {
            foreach (var typeEffect in data.TypeEffects(data.Type(source.TypeId)))
            {
                if (typeEffect.EffectId != SkillEffect) continue;
                var effect = data.Effect(SkillEffect);
                if (effect.Category != EffectCategory.Passive) continue;
                foreach (var modifier in data.Modifiers(effect))
                {
                    if (modifier.Func != ModifierFunc.LocationRequiredSkillModifier
                        || modifier.Domain != ModifierDomain.Ship
                        || modifier.Operation != (int)ModifierOperation.PostPercent
                        || modifier.ModifyingAttributeId != DurationBonus
                        || modifier.ModifiedAttributeId != PanicDuration || modifier.Filter != CoreOperation) continue;
                    // Preserve the independently implemented 2535 channel, all other module
                    // parameters/statistics and other effects even when they reach2788.
                    return true;
                }
            }
            return false;
        }
    }
}
