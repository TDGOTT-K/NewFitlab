using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Keep the shared classifier within its400-line limit without changing sibling decisions.
    private static EffectCoverageStatus StructureEwarCoverage(int effectId, out string reason)
    {
        if (effectId == 6682) return StructureWebStaticCoverage(out reason);
        if (effectId == 6684) return StructureDampStaticCoverage(out reason);
        if (effectId == 6686) return StructureWeaponDisruptionStaticCoverage(out reason);
        // Auto-decision #594 / 6164631772, locked12.1(3): applicable Pyfa source path only.
        reason = "SDE3503375 structureModuleEffectTargetPainter has no modifierInfo or expressions; "
            + "offensive Target binds discharge6/duration73/range54/falloff2044, not source writes; "
            + "complete unfiltered census is two published category66/group1719 default6683 bearers "
            + "35947/47366, no unpublished/excluded bearers, declared scripts or dynamic input/result mappings; "
            + "unchanged Pyfa v2.68.0/075d5c45 Effect6683 returns outside projected context; native "
            + "Citadel/Fit/Module Fortizar controls with restrictions enabled and actual ownership preserve "
            + "all fitted source and own-hull attributes across four online/active pairs, including all0/all5 "
            + "skills and four real owned-context handler calls; frozen legacy53ac7539 rejects category65 hulls "
            + "and category66 modules and has no6683 implementation; this is not a successful legacy no-op or "
            + "dual-reference capture; auto-decision #594 adopts applicable Pyfa source behavior at medium "
            + "confidence under12.1(3); independent rig modifiers6406/6407 remain generic; skill6400 and "
            + "NPC hull7004 do not include group1719; no fabricated skill/charge/hull bonuses; "
            + "native supporting captures add no ne-check cases "
            + "or whole-structure-fit certification; recipient signature changes, resistance/immunity, targeting, "
            + "range, payment, cycle/cooldown and lifecycle remain outside this slice; no admission, public API "
            + "or combat expansion, and ordinary target painter C7 coverage remains unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
