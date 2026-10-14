using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #578, ARCHITECTURE12.1(2); ship_scan.py audits the pinned sources and actual paired dispatch.
    private static EffectCoverageStatus ShipScanStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 shipScan has no modifierInfo or expressions; non-offensive, "
            + "non-assistance Target binds source6/73/125/510, not attribute transformations; "
            + "complete census443/1855/6525/6527/6529/6531/12604 is category7/group48 with default46; "
            + "published443/1855/6527 remain in S1; four unpublished bearers are audit-only; "
            + "no official mutation input/result mappings; unchanged Pyfa075d5c45 Effect46 inherits "
            + "empty BaseEffect.handler and frozen legacy53ac7539 ValidateScanner reads final source "
            + "parameters as outside_static_projection without attribute edges; ten genuine controls "
            + "cover all published variants plus Survey III and Signal Focusing Kit T2 pairs; "
            + "Survey and eight rig bearers independently supply generic744 cycle73 bonuses; no "
            + "group48 or range125/falloff510 modifiers; slot13/online16 stay separate; auto-decision "
            + "#578 uses ARCHITECTURE12.1(2), high confidence for fitted-source no-static only; "
            + "legacy assumed-cycle capacitor readouts do not certify payment; scan results, recipient "
            + "eligibility/visibility, range/falloff accuracy, activation/payment/timing and lifecycle "
            + "remain outside this slice; no runtime/API/admission expansion or sibling-effect changes";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
