using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #671 / 6226013895, ARCHITECTURE12.1(5), medium confidence.
    // Complete pinned SDE and original reference routes, not an inventory/name inference.
    // Source inspection is not numerical certification; do not substitute sibling ChainLightning8037.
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
            + "unchanged Pyfa v2.68.0/075d5c45 Effect6447 declares active only and inherits empty "
            + "BaseEffect.handler; native Citadel/Structure Module and canFitShipType routes admit "
            + "these categories and hull restrictions, and Module.calculateModifiedAttributes "
            + "dispatches the inherited handler in fitted module context when active; "
            + "neither reference implements a6447 static transformation; the official35928 description "
            + "describes striking multiple targets, not changing source or own-hull attributes; "
            + "auto-decision #671 / 6226013895 applies unchanged ARCHITECTURE12.1(5): "
            + "no additional fitted-source/own-hull static effect, medium confidence; "
            + "legacy rejection is not a no-op measurement, and original-source inspection is not "
            + "a collected answer; no new capture certifies numerical values or resolves6672 security context; "
            + "recipient damage/chaining, firing/targets/range/locks, activation/payment/fuel/"
            + "cycles/cooldowns and combat admission remain unimplemented outside this static classification; "
            + "no sibling effects, references, tolerances, calculation or public interfaces change";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
