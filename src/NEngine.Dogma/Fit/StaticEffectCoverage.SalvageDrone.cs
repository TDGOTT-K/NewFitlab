using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #579, ARCHITECTURE12.1(3); tools/capture/salvage_drone.py verifies the complete census and sources.
    private static EffectCoverageStatus SalvageDroneStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 salvageDroneEffect has no modifierInfo or expressions; non-offensive, "
            + "non-assistance Target binds discharge6, duration73 and range54 without falloff/resistance; "
            + "complete census is four category18/group1159 sole default5163 bearers32787/44274/55760/55761; "
            + "published32787/55760/55761 remain in S1, unpublished QA44274 is audit-only; "
            + "no official mutation input/result mappings; all four lack explicit6, so activation cost "
            + "is not certified as zero; frozen legacy53ac7539 EveUtilityDrones validates and projects "
            + "final fitted source73/54 and attributes, with outside_static_projection and no5163 edge "
            + "in bay or deployed state; EveCollectionDroneInputs distinguishes source902 from unknown "
            + "salvage success probability; unchanged Pyfa075d5c45 has no Effect5163, selecting empty "
            + "DummyEffect.handler with type=None and no actual dispatch in either state; it is not "
            + "a second implementation; six genuine paired captures cover all published types on All5 "
            + "Vexor, preserving identical bay/deployed source attributes and independent skill "
            + "effects5168/5170/8104 plus other generic hull/skill contributions; auto-decision #579 "
            + "uses unchanged ARCHITECTURE12.1(3), medium confidence for fitted-source no-static only; "
            + "salvage outcomes/probability/loot, recipient eligibility, drone orders/lifecycle and "
            + "runtime timing remain outside scope; no admission/public API expansion, sibling changes "
            + "or whole-S2/runtime completion claim";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
