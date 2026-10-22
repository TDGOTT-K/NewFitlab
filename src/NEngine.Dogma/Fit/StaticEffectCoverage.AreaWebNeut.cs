using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #663: source/own-hull boundary only, not recipient self-projection or runtime completion.
    // Pyfa 075d5c4585b48de6401cb52f74c679c6f994cf19: eos/effects.py:27389-27432,
    // eos/saveddata/module.py:907-959 dispatches local ('module',) versus projected context.
    // Frozen legacy 53ac75391ce1673a2fb591e676a351d10ef51c26: EveBurstProjector,
    // EveStaticUtilityActivation and EveFitting:613-615 apply only to category7/group842.
    private static EffectCoverageStatus AreaWebOrNeutStaticCoverage(int effectId, out string reason)
    {
        var web = effectId == 6476;
        reason = web
            ? "SDE 3503375 doomsdayAOEWeb: complete two-bearer audit retains published default "
                + "40635 category7/group842 and Standup47071 category66/group1331; "
            : "SDE 3503375 doomsdayAOENeut: complete two-bearer audit retains published default "
                + "40636 category7/group842 and Standup35944 category66/group1331; ";
        reason += "offensive active effect has no modifierInfo or expression; discharge6/duration73 "
            + "bind activation inputs, with no range/falloff/resistance binding; "
            + "unchanged Pyfa v2.68.0 handler covers both ordinary and Standup modules and returns "
            + "outside projected context; local module context adds no source-module or own-hull writes; ";
        reason += web
            ? "projected Effect6476 boosts recipient maxVelocity from final source speedFactor20; "
                + "raw speed20=-55 and effect duration2280=40000ms are independent of activation73; "
                + "source remoteResistanceID2138 names recipient resistance2115, not a source multiplier; "
            : "projected Effect6477 reads final source amount97/period73 and registers recipient addDrain; "
                + "raw amount97=3000 (ordinary) or 4000 (Standup); no web-style duration2280 is required; "
                + "source remoteResistanceID2138 names recipient resistance2045, not a source multiplier; ";
        reason += "source range54 is independently supplied despite no effect binding; frozen legacy "
            + "EveBurstProjector validates ordinary default group842 sources requiring27911 and "
            + "EveFitting records outside_static_projection without source edges; that legacy route "
            + "does not establish Standup support; independent skill2982 period, hull6713 web strength "
            + "and structure7030 period/cost modifiers remain generic; existing kb-23919 supplies only "
            + "one online ordinary-neut observation (6=8250,73=360000,54=200000,97=3000), not active "
            + "or whole-family numerical captures; automatic decision #663 under ARCHITECTURE12.1(2)/(3) "
            + "classifies source-only no-static at medium confidence; recipient velocity/capacitor changes, "
            + "area membership, targets/range/locks, activation/payment/cycles/cooldowns and combat "
            + "admission remain unimplemented runtime behavior; sibling area effects are unchanged; "
            + "https://github.com/TDGOTT-K/NewFitlab/issues/663#issuecomment-6224267830";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
