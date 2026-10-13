using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #559 / 6156174780: unchanged reference agreement, fitted source only.
    // Pyfa: 075d5c4585b48de6401cb52f74c679c6f994cf19, eos/effects.py Effect6692.
    // Legacy: 53ac75391ce1673a2fb591e676a351d10ef51c26, EveUtilityDrones/EveFitting/NativeEwarDrone.
    private static EffectCoverageStatus TargetPaintEntityStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 remoteTargetPaintEntity has no modifierInfo or expressions; "
            + "offensive Target effect binds discharge6/duration73/range54, not source attribute writes; "
            + "no falloff or resistance binding; source2138=2114 selects recipient painter resistance; "
            + "complete unfiltered typeDogma audit finds exactly six published category18 bearers: "
            + "group639 sole/default6692 Berserker23512, Valkyrie23721 and Warrior23723 TP drones, "
            + "and group100 secondary6692/default10 Skimmer92461, Darter92462 and Meganeura92463 TP drones; "
            + "no unpublished bearers or applicable dynamic input/result mappings; descriptions identify "
            + "target painting, including hybrid combat chassis that also house a target painter; "
            + "unchanged Pyfa v2.68.0 Effect6692 returns outside projected context; owned drone dispatch "
            + "selects passive effects, while its projected branch checks immunity/range and boosts only "
            + "recipient signatureRadius from source signatureRadiusBonus with stacking penalties; "
            + "all six pinned-database dispatches select this handler; frozen legacy EveUtilityDrones "
            + "validates group639/default6692 and reads final target_painter source parameters, while "
            + "EveFitting records outside_static_projection without adding source edges; hybrid group100 "
            + "uses default10 and records inactive_state for secondary6692 without a source transformation; "
            + "auto-decision #559 / 6156174780 under ARCHITECTURE 12.1(2) classifies source-only no-static "
            + "at medium confidence, not numerical captures or recipient coverage; independent generic "
            + "skill/hull modifiers, hybrid damage and existing module painter C7 coverage stay unchanged; "
            + "all six omit explicit cost6, which does not establish free activation; legacy NativeEwarDrone "
            + "reports unknown source cost and uses zero only in a separate opt-in group639 hard-range "
            + "maintained experiment, not ordinary fitting or a hybrid-drone runtime reference; recipient "
            + "signature changes, resistance/immunity/stacking, eligibility, distance application, payment, "
            + "timing and drone lifecycle remain unimplemented here; no API or admission expansion";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
