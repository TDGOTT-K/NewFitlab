namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #665: complete pinned SDE census and original frozen legacy 53ac7539 source inspection only.
    // EveBurstProjector validates category7/group842/skill27911, not category66/group1331.
    // EveStaticUtilityActivation/EveFitting record outside_static_projection without adding source edges.
    // The category66 bearers must not inherit the category7 reference's conclusion.
    // Retained Pyfa class presence is not evidence of its handler's owned/structure behavior.
    // Keep the whole-effect residual until an applicable Standup source route can be inspected.
    // This is an input limitation, not a requirement for two references or a game-rule disagreement.
    private static string RuntimeResidualReason(int effectId, string detail)
    {
        if (effectId is not (6478 or 6479))
            return "no static attribute implementation established for this runtime exclusion; " + detail;
        var source = effectId == 6478
            ? "doomsdayAOEPaint binds discharge 6 and duration 2400; published default bearers "
                + "40698 (category7/group842) and 47072 (category66/group1331); "
                + "legacy reads fitted source 554 and recipient-resistance reference 2138 -> 2114; "
            : "doomsdayAOETrack binds discharge 6 and duration 2397; published default bearers "
                + "40699 (category7/group842) and 47074 (category66/group1331); "
                + "legacy reads fitted source 349/351/767/547/596/847/848 "
                + "and recipient-resistance reference 2138 -> 2113; ";
        return "SDE 3503375 " + source
            + "complete unfiltered census has no other bearers; both effects are offensive Active "
            + "without modifierInfo, expressions or range/falloff/resistance bindings; "
            + "descriptions specify affected ships, including missile disruption for Standup tracking; "
            + "unchanged frozen legacy EveBurstProjector/EveStaticUtilityActivation/EveFitting "
            + "validates default category7/group842/skill27911 sources without source-module or own-hull "
            + "attribute edges and records outside_static_projection; adopt that applicable ship-source "
            + "boundary at medium confidence under ARCHITECTURE12.1(3); legacy rejects category66, "
            + "so no Standup no-op is established by that implementation; retained Pyfa handler inventory "
            + "lists both classes but original handlers are unavailable for inspection; Standup fitted-source "
            + "applicability remains unresolved, keeping whole-effect unimplemented, not requiring dual agreement; "
            + "independent skill/hull/structure effects 2982/6615/6618/7030, installation 12/13/16 "
            + "and all independent source/charge modifiers remain unchanged; "
            + "recipient paint/disruption, area membership, targets/locks/range, payment, cycles/cooldowns "
            + "and combat admission remain unimplemented; source inspection is not capture or numerical certification; "
            + "automatic decision #665: https://github.com/TDGOTT-K/NewFitlab/issues/665#issuecomment-6220475638";
    }
}
