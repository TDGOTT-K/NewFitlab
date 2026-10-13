using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Pyfa v2.68.0 eos/effects.py:27-33,387-395: Effect54 inherits the empty BaseEffect.handler.
    // Frozen legacy 53ac75391ce1673a2fb591e676a351d10ef51c26:
    // Dogma/EveTargetingUtility.cs:7-28 validates source parameters, without attribute edges;
    // EveStaticUtilityActivation.cs:19-20 dispatches54; EveFitting.cs:613-616 excludes target outcomes.
    // The linked decision retains the pinned SDE and reference-source evidence together.
    private static EffectCoverageStatus ClassifyPassiveTargeting(out string reason)
    {
        reason = "SDE 3503375 targetPassively has no modifierInfo; discharge 6 and duration 73 "
            + "bind activation cost/cycle, not static attribute writes; complete six-bearer audit "
            + "retains all published default category7/group82 modules; descriptions specify locking "
            + "without alerting the target, not range/scan-resolution/target-count bonuses; "
            + "unchanged Pyfa v2.68.0 Effect54 inherits the empty BaseEffect.handler, while frozen legacy "
            + "EveStaticUtilityActivation/EveTargetingUtility only validates source 6/73 and records "
            + "outside_static_projection without attribute edges; installation/online effects 13/16 "
            + "and existing derived capacitor readouts remain separate; passive locking, notification "
            + "suppression, activation/payment and target lifecycle remain unimplemented runtime behavior; "
            + "no numerical reference or runtime support is certified; source decision at medium confidence: "
            + "https://github.com/TDGOTT-K/NewFitlab/issues/528#issuecomment-6147607627";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
