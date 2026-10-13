using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus ClassifyRemoteSensorDampEntity(out string reason)
    {
        reason = "SDE 3503375 remoteSensorDampEntity has no modifierInfo or expression; 6/73/54 bind "
            + "activation inputs, 309/566 hold source strengths and 2138 selects recipient resistance 2112; "
            + "all six published category18 bearers are retained: group639 defaults 23506/23713/23715 "
            + "and group100 non-defaults 92464/92465/92466, whose independent default attack is effect10; "
            + "unchanged Pyfa Effect6693 writes recipient maxTargetRange and scanResolution only in "
            + "projected context, with range/immunity checks and stacking penalties; owned-drone dispatch "
            + "selects passive effects, so deployment does not invoke 6693 on the source fit; "
            + "frozen legacy retains utility source parameters as outside_static_projection for group639 "
            + "and reports inactive_state for group100 secondary 6693; six genuine bay/deployed pairs "
            + "retain common source attributes and owner sensors without certifying recipient values; "
            + "generic source bonuses and independent combat-drone damage remain separate; legacy "
            + "NativeEwarDrone is an explicitly gated zero-cost hard-range experiment, not proof of "
            + "actual source cost (attribute6 is absent); drone recipient dampening, resistance, stacking, "
            + "targeting/range, payment and lifecycle remain unimplemented runtime behavior here, "
            + "distinct from the existing module6422 combat slice; source-boundary decision, medium confidence: "
            + "https://github.com/TDGOTT-K/NewFitlab/issues/544#issuecomment-6151404209";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
