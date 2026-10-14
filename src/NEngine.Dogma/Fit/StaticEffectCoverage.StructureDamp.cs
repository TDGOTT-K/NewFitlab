using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus StructureEwarStaticCoverage(int id, out string reason) => id == 6684
        ? StructureDampStaticCoverage(out reason) : StructureWebOrPainterStaticCoverage(id, out reason);

    // Auto-decision #595 / 6164503238, unchanged ARCHITECTURE12.1(3), applicable native Pyfa source only.
    private static EffectCoverageStatus StructureDampStaticCoverage(out string reason)
    {
        reason = "SDE3503375 structureModuleEffectRemoteSensorDampener has no modifierInfo or expressions; "
            + "offensive Target binds discharge6/duration73/range54/falloff2044 and distribution1, "
            + "not source writes; no effect resistance binding, source2138 selects recipient2112; "
            + "complete unfiltered census is two published category66/group1719 default6684 bearers35941/47368, "
            + "no unpublished/excluded bearers, declared scripts or dynamic input/result mappings; "
            + "unchanged Pyfa v2.68.0/075d5c45 Effect6684 returns outside projected context; native "
            + "Citadel/Fit/Module Fortizar controls with restrictions enabled and proper ownership preserve "
            + "every exported source and own-hull attribute in eight online/active pairs and eight actual "
            + "owned-module handler calls: both variants, all0/all5 and legal L-rig37254 in nullsec/highsec; "
            + "independent rig6406/6407 preserves range/falloff and cost bonuses; skill6400 does not target1719, "
            + "so no fabricated skill, script or hull bonuses; installation13/16 remains independent; "
            + "existing input cannot express rig security context; retained nullsec mismatch is tracked by596, "
            + "bounded engine comparisons use representable explicit highsec rig controls without changing6672; "
            + "frozen legacy53ac7539 rejects category65 hulls/category66 modules and has no6684 implementation; "
            + "source inspection is not successful legacy no-op controls or dual-reference agreement; "
            + "auto-decision #595 / 6164503238 adopts applicable Pyfa source behavior at medium confidence "
            + "under12.1(3); native supporting captures add no ne-check cases or whole-structure-fit certification; "
            + "recipient sensor changes, resistance/immunity, locks, target selection, range, payment, "
            + "cycle/cooldown/lifecycle remain outside this slice; no admission, public API or combat expansion; "
            + "ordinary damp6422/C7,2757,6682 and known partial own-hull effects remain unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
