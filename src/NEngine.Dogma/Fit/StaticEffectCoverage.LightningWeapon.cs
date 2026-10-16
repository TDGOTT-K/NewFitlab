using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #671: a precise residual, not a no-static decision or a reference capture.
    // Complete original SDE tables match the pinned manifest; retained handler IDs do not
    // establish the applicable Pyfa implementation. Do not substitute sibling ChainLightning8037.
    private static EffectCoverageStatus LightningWeaponStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 lightningWeapon has no modifierInfo or expressions; "
            + "offensive Target binds discharge6 and duration73 only, with no range/falloff/"
            + "tracking/resistance binding; complete unfiltered census has only published "
            + "category66/group1333 default bearer35928, Standup Arcing Vorton Projector I; "
            + "non-default slot12 and online16 remain separate; source114/116/117/118 and "
            + "2104/2105/2106 are declared inputs, not transformations attributed to6447; "
            + "no declared required skills, charge groups/size or official mutation mappings; "
            + "independent group1333 rig effects6417/6475 on37274/37275 add2278->2106 and "
            + "2277->2104 through the generic compiler; skill37797 uses208 to scale66 by "
            + "level and6679 to modify source73, independently of6447; "
            + "allowed hulls35834/40340 retain independent6565/6568/7008/7030/7039/7040: "
            + "6565 modifies rig inputs including2278, 7008/7040 modify hull hitpoints, "
            + "7030 targets groups1328/1331 and7039 targets missile groups1546/1547, "
            + "not this group1333 weapon; no hull write is attributed to6447; "
            + "frozen legacy53ac7539 EveFitting rejects category65 hulls with EVE_SHIP_CATEGORY "
            + "and category66 modules with EVE_MODULE_CATEGORY before effect evaluation; "
            + "there is no dedicated6447 route in that frozen source; "
            + "retained unchanged Pyfa v2.68.0 handler inventory lists Effect6447, "
            + "but its original handler and applicable structure dispatch were unavailable "
            + "to the permitted source audit; class presence does not establish source/own-hull "
            + "applicability, and legacy rejection is not a no-op measurement; "
            + "no retained35928 fitted control or new reference capture certifies numerical values; "
            + "#671 retains unimplemented fitted-source/own-hull applicability pending applicable "
            + "original-reference inspection, not dual-reference agreement or server-internals proof; "
            + "ARCHITECTURE12.1 remains unchanged: a sole applicable non-known-bad implementation "
            + "is sufficient at medium confidence, and step5 remains available when its conditions hold; "
            + "recipient damage/chaining, firing/targets/range/locks, activation/payment/fuel/"
            + "cycles/cooldowns and combat admission remain outside this source-only residual; "
            + "no sibling effects, references, tolerances, calculation or public interfaces change";
        return EffectCoverageStatus.Unimplemented;
    }
}
