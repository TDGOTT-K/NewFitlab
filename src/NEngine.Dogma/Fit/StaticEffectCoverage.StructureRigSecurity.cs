using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus AttributedCoverage(int effectId, out string reason) => effectId switch
    {
        6732 => ArmorCommandBurst.StaticCoverage(out reason),
        6733 => ShieldCommandBurst.StaticCoverage(out reason),
        6734 => SkirmishCommandBurst.StaticCoverage(out reason),
        6736 => MiningBurst.StaticCoverage(out reason),
        6753 => TitanPhenomena.StaticCoverage(out reason),
        6672 => StructureRigSecurityStaticCoverage(out reason),
        6447 => LightningWeaponStaticCoverage(out reason),
        _ => AreaDampOrBubbleStaticCoverage(effectId, out reason),
    };

    private static EffectCoverageStatus StructureRigSecurityStaticCoverage(out string reason)
    {
        reason = "partial: SDE3503375 structureCombatRigSecurityModification has11 passive ItemModifier "
            + "itemID PostMultiply edges from2358 to2278/2435/2436/2437/2438/2439/2440/2441/2442/2449/2748; "
            + "complete unfiltered census retains32 published category66 non-default6672 bearers; "
            + "unchanged Pyfa v2.68.0/075d5c45 early passive Effect6672 selects2358 for HISEC,2356 for "
            + "LOWSEC and2357 for NULLSEC/WSPACE; unspecified native security defaults to NULLSEC; "
            + "FitInput has no system-security context; current generic compiler preserves2358-only "
            + "numerical behavior, representing the HISEC branch without a complete security contract; "
            + "20 native Fortizar35833/source35941 or47368/legal rig37254 All5 online/active controls "
            + "retain full source/rig/own-hull attributes within each pair and actual6672 dispatch; "
            + "source cost I/II is250/300 HISEC versus220/264 default NULLSEC, LOWSEC and WSPACE; "
            + "other bearers are census-only, not whole-family numerical certification; frozen legacy53ac7539 "
            + "rejects structure hull/module fitting, not a successful no-op or dual-reference capture; "
            + "auto-decision #596 / 6165749306 adopts sole applicable Pyfa at medium confidence under12.1(3); "
            + "overall status is unimplemented until separately scoped explicit context support; "
            + "independent hull6565/rig6406/6407 and6684 source classification remain unchanged; "
            + "preserve all prior cases/raw references including595 NULLSEC and HISEC controls; "
            + "no public input/API, admission, runtime gate, numerical, tolerance or reference-policy change";
        return EffectCoverageStatus.Unimplemented;
    }
}
