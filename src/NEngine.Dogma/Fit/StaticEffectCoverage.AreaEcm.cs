using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #667 / 6225199793, locked ARCHITECTURE12.1(3): applicable pinned Pyfa also covers Standup sources.
    // Legacy's ship-only implementation is not used to certify the category66 bearer.
    // Source applicability is distinct from captured fitted values and recipient/runtime support.
    private static EffectCoverageStatus AreaEcmStaticCoverage(out string reason)
    {
        reason = "SDE3503375 doomsdayAOEECM is offensive Active with no modifierInfo or expressions; "
            + "discharge6/duration2398/resistance2253 bind activation and recipient inputs, not source writes; "
            + "complete unfiltered census is published27678 category7/group842 and47069 category66/group1331, "
            + "plus unpublished41350 category7/group842, all default6513; "
            + "unchanged legacy53ac7539 EveStaticUtilityActivation/EveBurstProjector validates only default "
            + "category7/group842 sources requiring27911, reads final238/239/240/241 strength,6/2398/54 "
            + "and2280, and records outside_static_projection without source-module or own-hull writes; "
            + "2398 is the activation cycle,2280 recipient duration, and2138 points to2253, not a source multiplier; "
            + "unchanged Pyfa v2.68.0/075d5c45 Effect6513 explicitly covers ship and Standup modules; "
            + "native Module accepts category66 Structure Modules and owned-source dispatch uses module context; "
            + "Effect6513 returns immediately outside projected context, before any source or own-hull write; "
            + "auto-decision #667 / 6225199793 adopts source-only no-static at medium confidence under12.1(3); "
            + "Standup47069 uses this applicable Pyfa implementation alone, not the legacy ship-only validator; "
            + "legacy rejects category65/66 fitting, so no successful Standup legacy or dual agreement is claimed; "
            + "unpublished41350 is census-only, not a validated control; the assumed-cycle capacitor consumer "
            + "is a separate derived readout, not activation/payment; independent skill2982 and hull6616 "
            + "modify ship-module2398, structure7030 modifies group1331/2398 and6, and installation12/13/16 "
            + "remain separate; no source/skill/hull/charge modifier is suppressed or attributed to6513; "
            + "recipient ECM, area membership, locks/targets/range, payment/cycle/cooldown/activation gameplay "
            + "remain unimplemented runtime; no combat admission or public-interface expansion; "
            + "source inspection and metadata regression are not captures or fitted-value certification";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
