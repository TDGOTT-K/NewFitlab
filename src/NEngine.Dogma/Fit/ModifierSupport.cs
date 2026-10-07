using NEngine.Data;
using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

/// <summary>The generic compiler's support boundary, also used by the coverage inventory.</summary>
internal static class ModifierSupport
{
    public static EffectCoverageCategory Classify(in Modifier modifier, out string reason)
    {
        if (modifier.Func == ModifierFunc.EffectStopper)
        {
            reason = "EffectStopper controls running effects; static fitting does not execute it";
            return EffectCoverageCategory.Runtime;
        }
        if (modifier.Func is not (ModifierFunc.ItemModifier or ModifierFunc.LocationModifier
            or ModifierFunc.LocationGroupModifier or ModifierFunc.LocationRequiredSkillModifier
            or ModifierFunc.OwnerRequiredSkillModifier))
            return Gap($"unsupported modifier function {(int)modifier.Func}", out reason);
        if (modifier.Operation is < -1 or > 7)
            return Gap($"unsupported modifier operation {modifier.Operation}", out reason);
        if (modifier.Domain is not (ModifierDomain.Ship or ModifierDomain.Structure or ModifierDomain.Char
            or ModifierDomain.Item or ModifierDomain.Other or ModifierDomain.Target))
            return Gap($"unsupported modifier domain {(int)modifier.Domain}", out reason);
        if (modifier.Domain == ModifierDomain.Target)
        {
            reason = "target domain requires a combat target; static fitting has none";
            return EffectCoverageCategory.Runtime;
        }
        if (modifier.Func == ModifierFunc.OwnerRequiredSkillModifier && modifier.Domain != ModifierDomain.Char)
            return Gap("OwnerRequiredSkillModifier requires the character domain", out reason);
        if (modifier.Func is ModifierFunc.LocationModifier or ModifierFunc.LocationGroupModifier
            or ModifierFunc.LocationRequiredSkillModifier
            && modifier.Domain is not (ModifierDomain.Ship or ModifierDomain.Structure or ModifierDomain.Char))
            return Gap("location selectors require a hull or character location", out reason);
        reason = "supported generic modifier function, operation and domain";
        return EffectCoverageCategory.Generic;
    }

    private static EffectCoverageCategory Gap(string message, out string reason)
    {
        reason = message;
        return EffectCoverageCategory.Gap;
    }
}
