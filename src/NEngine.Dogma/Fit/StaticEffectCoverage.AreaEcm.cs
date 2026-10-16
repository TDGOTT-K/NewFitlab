using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #667 / 6220719516, locked ARCHITECTURE12.1(3): the applicable inspected legacy path is ship-only.
    // A precise residual is intentional: one effect entry also covers the category66 Standup bearer.
    // Missing original Pyfa evidence is not a demonstrated no-op or a conflicting game-rule finding.
    private static EffectCoverageStatus AreaEcmResidualCoverage(out string reason)
    {
        reason = "SDE3503375 doomsdayAOEECM is offensive Active with no modifierInfo or expressions; "
            + "discharge6/duration2398/resistance2253 bind activation and recipient inputs, not source writes; "
            + "complete unfiltered census is published27678 category7/group842 and47069 category66/group1331, "
            + "plus unpublished41350 category7/group842, all default6513; "
            + "unchanged legacy53ac7539 EveStaticUtilityActivation/EveBurstProjector validates only default "
            + "category7/group842 sources requiring27911, reads final238/239/240/241 strength,6/2398/54 "
            + "and2280, and records outside_static_projection without source-module or own-hull writes; "
            + "2398 is the activation cycle,2280 recipient duration, and2138 points to2253, not a source multiplier; "
            + "auto-decision #667 / 6220719516 adopts this applicable ship-source no-write behavior at "
            + "medium confidence under12.1(3); unpublished41350 is census-only, not a validated control; "
            + "the assumed-cycle capacitor consumer is a separate derived readout, not activation/payment; "
            + "residual: Standup47069 source/own-hull applicability is unresolved because legacy rejects "
            + "category65/66 fitting and its6513 validator is ship-only; the retained Pyfa handler-name "
            + "inventory lists6513 but original applicable handler evidence is unavailable, so it establishes "
            + "neither a Standup no-op nor dual-reference agreement; independent skill2982 and hull6616 "
            + "modify ship-module2398, structure7030 modifies group1331/2398 and6, and installation12/13/16 "
            + "remain separate; no source/skill/hull/charge modifier is suppressed or attributed to6513; "
            + "recipient ECM, area membership, locks/targets/range, payment/cycle/cooldown/activation gameplay "
            + "remain unimplemented runtime; no combat admission or public-interface expansion; "
            + "source inspection and metadata regression are not captures or fitted-value certification";
        return EffectCoverageStatus.Unimplemented;
    }
}
