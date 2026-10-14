using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #570, ARCHITECTURE12.1(2); tools/capture/cargo_scan.py audits sources and paired controls.
    private static EffectCoverageStatus CargoScanStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 cargoScan has no modifierInfo or expressions; non-offensive, "
            + "non-assistance Target binds discharge6, duration73 and cargoScanRange126, not "
            + "static attribute transformations; no falloff/resistance binding; complete unfiltered "
            + "census is six category7/group47 default bearers442/2038/6129/6131/6133/6135; "
            + "four published442/2038/6131/6135 remain in S1, unpublished6129/6133 are audit-only; "
            + "no official input/result mutation mappings; unchanged Pyfa075d5c45 Effect47 is "
            + "active and inherits empty BaseEffect.handler; frozen legacy53ac7539 validates final "
            + "source6/73/126 via EveStaticUtilityActivation.ValidateScanner and records "
            + "outside_static_projection without attribute edges; ten genuine online/active "
            + "controls cover every published module on Rifter and T2 on Rorqual; actual Pyfa "
            + "dispatch and legacy traces preserve fitted source values; independent Survey744 and "
            + "Rorqual3493 write cycle73 and1235->126 through the generic compiler; slot13/online16 stay separate; "
            + "auto-decision #570 uses ARCHITECTURE12.1(2), high confidence for fitted-source "
            + "no-static only; legacy assumed-cycle capacitor readouts do not certify payment; "
            + "cargo scan results, recipient eligibility/visibility, targeting, range checks, "
            + "cycle/payment timing and lifecycle remain unsupported by this slice; no scanning, "
            + "recipient, combat or script API/admission expansion and no sibling-effect changes";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
