using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Direct fitting requirements are warnings, independent of effects and item state.</summary>
internal static class FitSkills
{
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
            // Consult the profile even when a level-zero skill has no compiled skill instance.
            var actual = profile.Level(requirement.SkillTypeId);
            if (actual >= requirement.Level) return;
            var skillName = data.Name(data.Type(requirement.SkillTypeId));
            issues.Add(FitIssue.MissingSkill(item, requirement, skillName, actual));
        }
    }
}
