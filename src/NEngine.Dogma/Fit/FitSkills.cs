using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Direct fitting requirements are warnings, independent of effects and item state.</summary>
internal static class FitSkills
{
    /// <summary>
    /// Visit hull, modules and loaded charges in the compiled item order. Requirements retain the pinned
    /// SDE requiredSkillN order; do not enumerate FitItem.Skills, which loses levels and is a set.
    /// Only requirements declared on each fitted type are checked, never prerequisites of its skills.
    /// </summary>
    public static void Check(StaticData data, IReadOnlyList<FitItem> items, SkillProfile profile,
        List<FitIssue> issues)
    {
        foreach (var item in items)
        {
            if (item.Kind is not (ItemKind.Hull or ItemKind.Module or ItemKind.Charge)) continue;
            // Unresolved EFT items already use the pipeline's negative type sentinel.
            if (item.TypeId < 0) continue;
            CheckItem(data, item, profile, issues);
        }
    }

    private static void CheckItem(StaticData data, FitItem item, SkillProfile profile, List<FitIssue> issues)
    {
        ref readonly var type = ref data.Type(item.TypeId);
        foreach (var requirement in data.RequiredSkills(type))
        {
            // Consult the profile even when a level-zero skill has no compiled skill instance.
            var actual = profile.Level(requirement.SkillTypeId);
            if (actual >= requirement.Level) continue;
            var skillName = data.Name(data.Type(requirement.SkillTypeId));
            issues.Add(FitIssue.MissingSkill(item, requirement, skillName, actual));
        }
    }
}
