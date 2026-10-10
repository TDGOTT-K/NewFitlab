using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial record ReferenceExclusions
{
    /// <summary>Automatic decision #286: frozen legacy incorrectly applies BCS missile damage
    /// multipliers to bombs. Adopt Pyfa's fitted bomb damage, retaining racial hull bonuses.
    /// Admitted identities and SDE effect enablement select the scope, independently of compiled
    /// edges and observed values, so missing hull bonuses and erroneous BCS bonuses still fail.
    /// Missing Pyfa remains a reference gap; no replacement damage is calculated here.</summary>
    private static void ExcludeBcsBombDamage(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int BcsDamage = 763, BombDeployment = 28073, ChargeCategory = 8;
        const int DamageBombs = 90, UtilityBombs = 864;
        if (!HasEnabledBcsDamage()) return;
        foreach (var charge in fit.Items)
        {
            if (charge.Kind != ItemKind.Charge || charge.CategoryId != ChargeCategory
                || charge.GroupId is not (DamageBombs or UtilityBombs)
                || !charge.Skills.Contains(BombDeployment)) continue;
            // All four channels can receive the incorrect BCS multiplier, including the
            // off-racial components of Focused Void Bomb. Other charge parameters, torpedoes
            // and statistics keep their comparison; bomb runtime/total-DPS exclusions stay fixed.
            foreach (var damage in new[] { 114, 116, 117, 118 })
                attributes.Add(new(charge.Index, damage));
        }

        bool HasEnabledBcsDamage()
        {
            foreach (var module in fit.Items)
            {
                if (module.Kind != ItemKind.Module) continue;
                foreach (var typeEffect in data.TypeEffects(data.Type(module.TypeId)))
                {
                    if (typeEffect.EffectId != BcsDamage) continue;
                    var category = data.Effect(BcsDamage).Category;
                    if (category == EffectCategory.Passive
                        || (category == EffectCategory.Online && module.State >= ModuleState.Online)) return true;
                }
            }
            return false;
        }
    }
}
