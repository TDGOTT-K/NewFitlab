using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #669 / 6225718020: each pinned Pyfa handler has active self writes; classification only, not runtime support.
    private static EffectCoverageStatus GallenteMinmatarSourceCoverage(int effectId, out string reason)
    {
        reason = effectId == 4491
            ? "SDE3503375 superWeaponGallente has exactly one bearer, published category7/group588 "
                + "module24554 with default4491 and independent non-default12/16; thermal118 is a source input; "
                + "allowed hulls1302..1305=671/42126/45649/78576; "
            : "SDE3503375 superWeaponMinmatar has exactly one bearer, published category7/group588 "
                + "module23674 with default4492 and independent non-default12/16; explosive116 is a source input; "
                + "allowed hulls1302..1305=23773/42126/42241/78576; ";
        reason += "offensive Target effect has no modifierInfo or expressions; discharge6/duration73 "
            + "bind source parameters, with no range/falloff/tracking/resistance binding; "
            + "neither source declares charge groups or dynamic input/result mappings; fuel713/714 is not "
            + "a loaded-charge modifier; independent skills24563/88377 use152 to scale292 before2402 writes "
            + "292 to114/116/117/118; skill41537 uses163 to scale293 before6642 writes293 to73; "
            + "both selectors require skill24563; these generic source bonuses and all installation/hull/charge "
            + "effects remain unchanged, including allowed hull warp-strength6647/6648/6649/6650; "
            + "each official source description places30s immobility and300s dock/tether/cloak/jump "
            + "restrictions after firing; source20/2266/852/2428/2427 alone do not implement an active snapshot; "
            + "unchanged frozen legacy53ac7539 EveFitting marks inactive effects inactive_state, "
            + "but active dispatch reaches unsupported_static/IMPERATIVE_EFFECT_ADAPTER_MISSING; "
            + "EveDoomsdayInputs explicitly maps each type/effect pair and reads final inputs only for "
            + "online inactive cold uncharged sources; NativeBattleSupported=false; this is not an active handler; "
            + "EveStaticIsolation retains non-installation dependencies unresolved, not certified own-hull values; "
            + "existing kb-671/high:0 and kb-23773/high:7 references are online-only, not activation pairs; "
            + "unchanged Pyfa075d5c45 Effect4491 and Effect4492 each declare their own active handler; "
            + "gamedata binds the actual ID and Module.calculateModifiedAttributes dispatches in owned "
            + "module context at normal pass, default-enabled, ACTIVE or higher, not online or projected; "
            + "each writes source20 -> hull37 stacking-penalized PostPercent and source852 -> hull104 ModAdd; "
            + "adopt this sole applicable non-known-bad source-static attribution at medium confidence "
            + "under unchanged ARCHITECTURE12.1(3), not sibling6201's separate owner ruling; "
            + "these active own-hull snapshot paths remain unimplemented in this engine, not no-static; "
            + "the classification-only change adds no handler or state dispatch; step(5) does not apply; "
            + "source inspection is not capture or numerical certification; siblings4489/4490 remain unchanged; "
            + "recipient damage, firing/target/range/locks, activation/payment/cycles/cooldowns and combat "
            + "support/admission are outside this residual source audit; "
            + "https://github.com/TDGOTT-K/NewFitlab/issues/669#issuecomment-6225718020";
        return EffectCoverageStatus.Unimplemented;
    }
}
