using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #666: ordinary legacy support and applicable native Pyfa Standup dispatch.
    // https://github.com/TDGOTT-K/NewFitlab/issues/666#issuecomment-6225145269
    private static EffectCoverageStatus AreaDampOrBubbleStaticCoverage(int effectId, out string reason)
    {
        var damp = effectId == 6481;
        reason = "SDE3503375 "
            + (damp ? "doomsdayAOEDamp binds discharge6/duration2399; "
                : "doomsdayAOEBubble binds discharge6/duration73; ")
            + "offensive Active action without modifierInfo, expressions or range/falloff/resistance bindings; "
            + "complete unfiltered census contains only published default "
            + (damp ? "40697(category7/group842) and47070(category66/group1331); "
                : "40696(category7/group842) and47073(category66/group1331); ")
            + "independent installation12/13 and online16 remain separate; no chargeGroup declarations "
            + "or official dynamic input/result mappings; frozen legacy53ac7539 "
            + "EveStaticUtilityActivation/EveBurstProjector validates default category7/group842 sources "
            + "requiring27911; EveFitting records outside_static_projection without source-module "
            + "or own-hull edges from this action; "
            + (damp ? "source309/566 are negative damp percentages and2138=2112 identifies recipient resistance; "
                : "bubble source has no damp-strength or2138 requirement; ")
            + "module54 is read independently of absent effect range binding;2280 is recipient-effect "
            + "duration, not activation cycle; fuel713/714 and warning/geometry2262/2279/2281 remain inputs; "
            + "assumed-cycle capacitor readouts do not implement payment or activation; "
            + "unchanged Pyfa v2.68.0/075d5c45 Effect6481 returns outside projected context and "
            + "Effect6482 returns unconditionally; gamedata.Effect resolves each ID to its native handler; "
            + "Module accepts both Module and Structure Module categories; local nonprojected dispatch "
            + "uses module-only context and active default handlers, with no group842 restriction; "
            + "native Fit/Citadel includes fitted structure modules in local calculation and requires "
            + "Standup modules on structures; this establishes applicable Standup47070/47073 source "
            + "behavior rather than inferring it from class presence or ordinary legacy support; "
            + "legacy rejects structure hull/module categories65/66 and its group842 path does not apply "
            + "to Standup group1331; auto-decision #666 under ARCHITECTURE12.1(3) adopts sole applicable "
            + "unchanged Pyfa for Standup at medium confidence, retaining accepted ordinary legacy "
            + "attribution; neither action adds independent fitted-source or own-hull transformations; "
            + "no dual-reference or step12.1(5) requirement; "
            + (damp ? "raw ordinary/Standup cost6=8250/13500, cycle2399=300000/90000, "
                    + "range54=500000/300000 and effect-duration2280=60000/60000; "
                : "raw ordinary/Standup cost6=8250/30000, cycle73=480000/150000, "
                    + "range54=500000/300000 and effect-duration2280=40000/60000; ")
            + "independent generic skill2982 modifies required-skill27911 cycles73/2399 from1193, "
            + "hull6617 modifies2399 from2388 and structure role7030 modifies group1331 cost/cycles "
            + "from2749; preserve these and all other source/skill/hull/charge effects; "
            + "this is source inspection, not reference capture or final fitted-value certification; "
            + "recipient damping/warp prevention, area membership, locks/range/targets, payment/cycle/"
            + "cooldown/activation gameplay remain unimplemented and outside scope; "
            + "static no-attribute-effect coverage is not combat/public API/admission expansion "
            + "and does not claim whole-family/S2 completion";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
