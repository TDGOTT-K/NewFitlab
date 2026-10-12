using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Direct fitting requirements are warnings, independent of effects and item state.</summary>
internal static class FitSkills
{
    /// <summary>Native Pyfa v2.68.0 Skill dispatch for Citadel, adopted by #471. Ships are unchanged.</summary>
    public static bool Applies(StaticData data, FitItem hull, FitItem source, int effectId)
    {
        if (hull.CategoryId != 65 || source.Kind != ItemKind.Skill) return true;
        // character.py dispatches only passive effects tagged structure in effects.py.
        if (effectId is 214 or 6396 or 6400 or 6401 or 6679) return true;
        // EOS multiplies these bonuses by skill.level at use; SDE pre-scales the same source operand.
        // Keep only the companion belonging to an admitted effect on this skill, including level zero.
        var consumer = effectId switch
        {
            213 => 214,   // maxTargetBonus
            152 => 6396,  // damageMultiplierBonus
            225 => 6400,  // capNeedBonus (also consumed by 6401)
            208 => 6679,  // durationBonus
            _ => -1,
        };
        if (consumer < 0) return false;
        foreach (var effect in data.TypeEffects(data.Type(source.TypeId)))
            if (effect.EffectId == consumer || (effectId == 225 && effect.EffectId == 6401)) return true;
        return false;
    }

    /// <summary>
    /// Visit retained fitting instances in compiled item order, including stowed and active drone groups.
    /// Admission has already excluded slot, count and position conflicts; do not inspect raw input lists.
    /// Requirements retain the pinned SDE requiredSkillN order; do not enumerate FitItem.Skills,
    /// which loses levels and is a set.
    /// Only requirements declared on each fitted type are checked, never prerequisites of its skills.
    /// </summary>
    public static void Check(StaticData data, IReadOnlyList<FitItem> items, SkillProfile profile,
        List<FitIssue> issues)
    {
        foreach (var item in items)
        {
            // Unresolved EFT items already use the pipeline's negative type sentinel.
            if (item.TypeId < 0) continue;
            // Character, skills and tactical modes are not fitted requirement subjects.
            switch (item.Kind)
            {
                case ItemKind.Hull:
                case ItemKind.Module:
                case ItemKind.Charge:
                case ItemKind.Drone:
                case ItemKind.Implant:
                case ItemKind.Booster:
                    CheckItem(data, item, profile, issues);
                    break;
            }
        }
    }

    private static void CheckItem(StaticData data, FitItem item, SkillProfile profile, List<FitIssue> issues)
    {
        if (item.Mutation is { } mutation)
            foreach (var requirement in mutation.Requirements(data)) Check(requirement);
        else
            foreach (var requirement in data.RequiredSkills(data.Type(item.TypeId))) Check(requirement);

        void Check(SkillRequirement requirement)
        {
            // Requirements consult the input profile, independently of modifier construction.
            var actual = profile.Level(requirement.SkillTypeId);
            if (actual >= requirement.Level) return;
            var skillName = data.Name(data.Type(requirement.SkillTypeId));
            issues.Add(FitIssue.MissingSkill(item, requirement, skillName, actual));
        }
    }
}
