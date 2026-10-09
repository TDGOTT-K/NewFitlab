using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #150 / 6071719407, current ARCHITECTURE 12.1 step 5.
    // The rejected real Starbase controls are a capture limitation, not measured fitted attributes.
    private static EffectCoverageStatus ClassifyStarbaseAnchoring(out string reason)
    {
        reason = "SDE 3503375 anchorDropForStructures/anchorLiftForStructures have no modifierInfo, "
            + "attribute bindings or expressions; complete audits retain identical 219-bearer sets, "
            + "including all 195 published category23 Starbases, with both actions non-default; "
            + "unchanged pinned Pyfa uses DummyEffect and frozen legacy has no anchoring implementation; "
            + "public POS documentation describes spatial/lifecycle sequencing, not static attribute writes; "
            + "auto-decision #150 / 6071719407 and current 12.1 step 5 establish no-static at medium confidence; "
            + "both references reject actual Starbase controls, so paired captures remain unsupported "
            + "and no base or final values are certified; anchoring/unanchoring state, timers, positioning "
            + "and lifecycle prerequisites remain unimplemented runtime structure behavior; "
            + "online effect901, tower bonuses and all independent attribute modifiers remain separate";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
