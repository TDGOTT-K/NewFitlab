using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #668: original SDE3503375 and frozen legacy53ac7539 source inspection, not a capture.
    // EveStaticIsolation validates these exact type/effect pairs, not a racial-name family.
    // Its installation-only footprint and inactive input reader do not establish whole-effect no-static.
    private static EffectCoverageStatus AmarrCaldariSuperweaponStaticCoverage(int effectId, out string reason)
    {
        var source = effectId == 4489
            ? "4489/superWeaponAmarr has sole published bearer24550, EM114, allowed hulls11567/42241"
            : "4490/superWeaponCaldari has sole published bearer24552, kinetic117, allowed hulls3764/45649";
        reason = "partial source applicability: SDE3503375 " + source
            + "; default category7/group588 action has separate slot12/online16; offensive Target binds6/73 "
            + "without modifierInfo or expressions and without range/falloff/tracking/resistance bindings; "
            + "independent skills24563/88377 use152/2402 for damage and41537 uses163/6642 for duration; "
            + "hull bonuses remain independent and no charge group is declared; descriptions place "
            + "immobility and dock/tether/cloak/jump restrictions after firing; frozen legacy53ac7539 "
            + "EveFitting leaves inactive actions inactive and active actions reach "
            + "IMPERATIVE_EFFECT_ADAPTER_MISSING; EveStaticIsolation validates the exact source pair "
            + "but isolates installation attributes only, leaving other source/own-hull dependencies unresolved; "
            + "EveDoomsdayInputs accepts online inactive cold uncharged sources only, reads final parameters "
            + "and sets NativeBattleSupported=false, not an active-source no-static implementation; "
            + "retained Pyfa v2.68.0 handler inventory includes this effect but original handler source "
            + "is unavailable for applicability inspection; existing kb-11567/kb-3764 online-only observations "
            + "do not establish active controls or other hull coverage; retain unimplemented static status, "
            + "not a whole-effect no-static verdict or runtime support; unchanged12.1(3) accepts a sole "
            + "applicable non-known-bad implementation, with no dual-reference or server-internals requirement; "
            + "recipient damage, targeting/range, activation/payment/cycles/cooldowns and self-restriction "
            + "lifecycle remain outside this slice; source inspection is not capture; "
            + "bounded audit: https://github.com/TDGOTT-K/NewFitlab/issues/668#issuecomment-6221006523";
        return EffectCoverageStatus.Unimplemented;
    }
}
