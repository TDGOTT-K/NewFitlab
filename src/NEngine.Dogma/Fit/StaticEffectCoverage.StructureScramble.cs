using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #660 / 6223698546, locked12.1(3), sole applicable unchanged Pyfa fitted-source path.
    private static EffectCoverageStatus StructureScrambleStaticCoverage(out string reason)
    {
        reason = "SDE3503375 structureWarpScrambleBlockMWDWithNPCEffect has three recipient modifiers: "
            + "targetID ItemModifier105 ->104 ModAdd, LocationRequiredSkillModifier1350 ->1349 ModAdd "
            + "skill3454 and ItemModifier1470 ->1470 PostAssignment; no source-domain rule or EffectStopper; "
            + "offensive Target binds discharge6/duration73/range54 and distribution1, not source writes; "
            + "complete unfiltered census is two published category66/group1442 default6222 bearers35949/47334 "
            + "with siblings13/16, sole declared group1551 script47336 and no input/result mutation mappings; "
            + "unchanged Pyfa v2.68.0/075d5c45 early active/projected Effect6222 returns outside projected context; "
            + "native Citadel35833/Fit/Module controls retain restrictions and actual ownership; both variants, "
            + "bare/scripted and all0/all5 give eight online/active pairs and eight real owned-module calls, "
            + "preserving all exported source and own-hull attributes within each pair; "
            + "independent generic skill6400 modifies source cost and script7026 modifies source54/1350; "
            + "installation13/16 and all other source skill/hull/charge modifiers remain separate and unchanged; "
            + "frozen legacy53ac7539 rejects category65 hulls/category66 modules and has no6222 implementation; "
            + "source inspection is not successful legacy no-op controls or dual-reference agreement; "
            + "auto-decision #660 / 6223698546 adopts applicable Pyfa fitted-source behavior at medium confidence "
            + "under12.1(3), not step(5) because modifierInfo is nonempty; supporting captures add no ne-check "
            + "cases or whole-structure-fit certification; recipient disruption, NPC behavior, MWD/MJD shutdown, "
            + "velocity reset, targeting/locks/range, activation/payment/cycles and lifecycle remain outside "
            + "this slice and unimplemented here; no admission, public API or combat expansion; "
            + "sibling classifications and existing references remain unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
