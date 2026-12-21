using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #665 / 6224811570: unchanged pinned Pyfa 075d5c45 resolves the earlier Standup source-input gap.
    // Native Module accepts Structure Module and supplies owned context ("module",), not "projected".
    // Effect6478/6479 return before any writes in that context, for both ship and Standup sources.
    // Legacy 53ac7539 remains applicable only to category7/group842/skill27911 ship sources.
    // Source inspection is not capture; projected recipient behavior remains runtime and unsupported.
    private static EffectCoverageStatus RuntimeResidualCoverage(int effectId, string detail, out string reason)
    {
        if (effectId == 6513) return AreaEcmStaticCoverage(out reason);
        if (effectId is not (6478 or 6479))
        {
            reason = "no static attribute implementation established for this runtime exclusion; " + detail;
            return EffectCoverageStatus.Unimplemented;
        }
        var source = effectId == 6478
            ? "doomsdayAOEPaint binds discharge 6 and duration 2400; published default bearers "
                + "40698 (category7/group842) and 47072 (category66/group1331); "
                + "legacy reads fitted source 554 and recipient-resistance reference 2138 -> 2114; "
            : "doomsdayAOETrack binds discharge 6 and duration 2397; published default bearers "
                + "40699 (category7/group842) and 47074 (category66/group1331); "
                + "legacy reads fitted source 349/351/767/547/596/847/848 "
                + "and recipient-resistance reference 2138 -> 2113; ";
        reason = "SDE 3503375 " + source
            + "complete unfiltered census has no other bearers; both effects are offensive Active "
            + "without modifierInfo, expressions or range/falloff/resistance bindings; "
            + "descriptions specify affected ships, including missile disruption for Standup tracking; "
            + "unchanged frozen legacy EveBurstProjector/EveStaticUtilityActivation/EveFitting "
            + "validates default category7/group842/skill27911 sources without source-module or own-hull "
            + "attribute edges and records outside_static_projection; legacy rejects category66, "
            + "so no Standup no-op is established by that implementation; unchanged pinned Pyfa v2.68.0/075d5c45 "
            + "Module accepts Structure Module, Fit pairs Standup sources with Citadel, and native owned dispatch "
            + "supplies module context without projected; Effect6478/6479 return before any attribute writes "
            + "outside projected context for both ship and Standup sources; adopt applicable Pyfa source behavior "
            + "as source-only no-static at medium confidence under ARCHITECTURE12.1(3), not requiring dual agreement; "
            + "independent skill/hull/structure effects 2982/6615/6618/7030, installation 12/13/16 "
            + "and all independent source/charge modifiers remain unchanged; "
            + "recipient paint/disruption, area membership, targets/locks/range, payment, cycles/cooldowns "
            + "and combat admission remain unimplemented; source inspection is not capture or numerical certification; "
            + "automatic decision #665: https://github.com/TDGOTT-K/NewFitlab/issues/665#issuecomment-6224811570";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
