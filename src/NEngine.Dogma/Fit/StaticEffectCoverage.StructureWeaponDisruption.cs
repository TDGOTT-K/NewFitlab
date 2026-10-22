using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #659 / 6223428503, unchanged ARCHITECTURE12.1(3): sole applicable Pyfa source path.
    private static EffectCoverageStatus StructureWeaponDisruptionStaticCoverage(out string reason)
    {
        reason = "SDE3503375 structureModuleEffectWeaponDisruption has no modifierInfo or expressions; "
            + "offensive Target binds discharge6/duration73/range54/falloff2044/resistance2113, not source writes; "
            + "complete unfiltered census is two published category66/group1719 default6686 bearers35945/47364, "
            + "with independent13/16, no unpublished/excluded bearers, declared scripts or mutation mappings; "
            + "unchanged Pyfa v2.68.0/075d5c45 Effect6686 returns outside projected context; native "
            + "Citadel35833/Fit/Module controls with restrictions enabled and actual ownership preserve "
            + "all exported source and own-hull attributes across four online/active pairs, both variants "
            + "with all0/all5 skills and four real owned-module handler calls; frozen legacy53ac7539 rejects "
            + "category65 hulls/category66 modules and has no6686 implementation; source inspection is not "
            + "successful legacy no-op capture or dual-reference agreement; auto-decision #659 / 6223428503 "
            + "adopts sole applicable Pyfa source behavior at medium confidence under12.1(3); independent "
            + "rig modifiers6406/6407 remain generic, without fabricated skill/script/hull bonuses; "
            + "supporting captures add no ne-check cases or whole-structure-fit numerical certification; "
            + "recipient turret/missile disruption, target selection/locks, resistance/immunity, range, payment, "
            + "cycles and lifecycle remain out of scope; no admission, public API or combat expansion; "
            + "sibling6684 and partial6672 decisions and independent modifiers remain unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
