using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #668 / 6225561904, unchanged12.1(3), medium confidence: source inspection, not a capture.
    // Pinned Pyfa075d5c45 has two independently defined active own-hull handlers.
    // Legacy installation isolation is partial, not a conflicting active implementation.
    private static EffectCoverageStatus AmarrCaldariSuperweaponStaticCoverage(int effectId, out string reason)
    {
        var source = effectId == 4489
            ? "4489/superWeaponAmarr has sole published bearer24550, EM114, allowed hulls11567/42241"
            : "4490/superWeaponCaldari has sole published bearer24552, kinetic117, allowed hulls3764/45649";
        reason = "established active own-hull applicability, static transformations unimplemented: SDE3503375 "
            + source
            + "; default category7/group588 action has separate slot12/online16; offensive Target binds6/73 "
            + "without modifierInfo or expressions and without range/falloff/tracking/resistance bindings; "
            + "independent skills24563/88377 use152/2402 for damage and41537 uses163/6642 for duration; "
            + "hull bonuses remain independent and no charge group is declared; each exact source declares "
            + "speedFactor20=-100 and siegeModeWarpStatus852=100; source2266 is speedFactorFloor, "
            + "not warp status; unchanged Pyfa v2.68.0/075d5c45 resolves each Effect<ID> independently "
            + "with normal runtime and activeByDefault=True; Module.calculateModifiedAttributes dispatches "
            + "owned module context at ACTIVE or above, not ONLINE; neither handler is projected or gang; "
            + "Effect4489 and Effect4490 each boost own-hull maxVelocity37 by final source speedFactor20 "
            + "with stackingPenalties=True and increase own-hull warpScrambleStatus104 by final source "
            + "siegeModeWarpStatus852; these imperative writes are absent from current static compilation; "
            + "unchanged12.1(3) adopts this sole applicable non-known-bad implementation at medium confidence "
            + "for source-static attribution only, without dual-reference or server-internals requirements; "
            + "step5 does not apply because an applicable implementation exists; frozen legacy53ac7539 "
            + "EveFitting leaves inactive actions inactive and active actions reach "
            + "IMPERATIVE_EFFECT_ADAPTER_MISSING; EveStaticIsolation validates the exact source pair "
            + "but isolates installation attributes only, leaving other source/own-hull dependencies unresolved "
            + "in that reference, not contradicting the applicable Pyfa handler; "
            + "EveDoomsdayInputs accepts online inactive cold uncharged sources only, reads final parameters "
            + "and sets NativeBattleSupported=false, not an active-source no-static implementation; "
            + "existing kb-11567/kb-3764 online-only observations "
            + "do not establish active controls or other hull coverage; retain unimplemented static status, "
            + "not a whole-effect no-static verdict or runtime support; descriptions place immobility "
            + "and dock/tether/cloak/jump restrictions after firing, without certifying their timing here; "
            + "recipient damage, targeting/range, activation/payment/cycles/cooldowns and self-restriction "
            + "lifecycle remain outside this slice; source inspection is not capture; "
            + "bounded audit: https://github.com/TDGOTT-K/NewFitlab/issues/668#issuecomment-6225561904";
        return EffectCoverageStatus.Unimplemented;
    }
}
