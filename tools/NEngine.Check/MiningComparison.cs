using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial record ReferenceExclusions
{
    /// <summary>Automatic decision #176, encoded by #273: legacy leaves the rookie hull's
    /// character 428 contribution disconnected from fitted mining yield. Adopt Pyfa only for
    /// eligible source drones under that passive SDE channel, independent of deployment.
    /// Match admitted identities and metadata, never compiled edges or observed values, so a
    /// missing bridge still fails. Missing Pyfa answers remain gaps, not generated yield values.</summary>
    private static void ExcludeDisconnectedMiningYield(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int HullEffect = 5030, HullBonus = 1831, CharacterPercent = 428;
        const int Mining = 17, MiningSkill = 3438, MiningAmount = 77;
        const int DroneCategory = 18, MiningDroneGroup = 101;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        if (!HasMiningCharacterBonus(hull, data)) return;
        foreach (var drone in fit.Items)
        {
            if (drone.Kind != ItemKind.Drone || drone.CategoryId != DroneCategory
                || drone.GroupId != MiningDroneGroup || !drone.Skills.Contains(MiningSkill)) continue;
            foreach (var typeEffect in data.TypeEffects(data.Type(drone.TypeId)))
            {
                if (typeEffect.EffectId != Mining || !typeEffect.IsDefault) continue;
                // Effect17's passive source handler consumes yield even though its SDE category
                // describes the runtime mining action. Deployment does not select this policy.
                // Ice drones, other hull bonuses, mining parameters and statistics stay compared.
                attributes.Add(new(drone.Index, MiningAmount));
            }
        }

        bool HasMiningCharacterBonus(FitItem source, StaticData staticData)
        {
            foreach (var typeEffect in staticData.TypeEffects(staticData.Type(source.TypeId)))
            {
                if (typeEffect.EffectId != HullEffect) continue;
                var effect = staticData.Effect(HullEffect);
                if (effect.Category != EffectCategory.Passive) continue;
                foreach (var modifier in staticData.Modifiers(effect))
                {
                    if (modifier.Func != ModifierFunc.ItemModifier || modifier.Domain != ModifierDomain.Char
                        || modifier.Operation != (int)ModifierOperation.PostPercent
                        || modifier.ModifyingAttributeId != HullBonus
                        || modifier.ModifiedAttributeId != CharacterPercent) continue;
                    // The adopted gap belongs to this explicit character channel only;
                    // independent skill/core/hull yield contributions are not legacy gaps.
                    return true;
                }
            }
            return false;
        }
    }
}
