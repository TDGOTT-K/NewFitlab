using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #540: https://github.com/TDGOTT-K/NewFitlab/issues/540#issuecomment-6151315380
    // ARCHITECTURE 12.1(6), not the no-modifier shortcut in step (5).
    // Primary source: SHA-pinned SDE 3503375 dogmaEffects.jsonl / typeDogma.jsonl.
    // Corroboration: EVE University POS Structures, revision 208669, warp battery sections.
    private static EffectCoverageStatus WarpStructureStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 warpScrambleForStructure is offensive Target with GUID effects.WarpScramble; "
            + "its complete modifier list is targetID ItemModifier 105 -> 104 (ModAdd), not empty; "
            + "the recipient warpScrambleStatus changes, with no fitted-source attribute write; "
            + "discharge 6, duration 505, range 103 and NPC usage chance 504 remain activation bindings, "
            + "not ship-module duration/range 73/54; official description attempts to prevent the target "
            + "from warping, corroborated by EVE University POS Structures revision 208669; "
            + "auto-decision #540 / 6151315380 under ARCHITECTURE 12.1(6) classifies source-only no-static "
            + "at medium confidence; step (5) does not apply because modifierInfo is nonempty; "
            + "complete seven-bearer audit retains all six published category23/group443 default batteries: "
            + "17181/17182/27563/27565/27567/27569; unpublished group319 type42690 remains outside inventory; "
            + "unchanged Pyfa v2.68.0 has no Effect2481 and dispatches to empty DummyEffect.handler, "
            + "while Ship/Module validation rejects these Starbase batteries; "
            + "the prior frozen legacy53ac7539 audit in issuecomment6150912961 reports no applicable 2481 "
            + "implementation and rejects Starbase fitting; it is attributed evidence, not a new capture; "
            + "reference rejection is not a successful no-op measurement and no battery fitted values "
            + "or paired reference captures are certified; no fitting admission is added; "
            + "base source attributes, independent modifiers and fitting/online/anchoring effects "
            + "remain separate and unchanged; recipient warp-scramble application remains unsupported runtime; "
            + "payment, timing, targeting, range eligibility, immunity, MWD/MJD behavior and recipient "
            + "lifecycle are neither implemented nor adjudicated by this source-static decision";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
