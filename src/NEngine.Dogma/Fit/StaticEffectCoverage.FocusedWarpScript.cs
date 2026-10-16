using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #662: https://github.com/TDGOTT-K/NewFitlab/issues/662#issuecomment-6220160179
    // Primary SDE target/source attribution under 12.1(6), not the empty-modifier shortcut in (5).
    // Frozen 53ac7539 EveFitting/EveFocusedInterdiction corroborate the separate source graph.
    private static EffectCoverageStatus FocusedWarpScriptStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 focused warp scripts 45010/29003 bind default target effects 6848/6849; "
            + "all nine/three modifiers address recipients: 105 -> 104 ModAdd, 1470 -> 1470 assignment "
            + "and 1974 -> 1973 ModAdd; 6848 additionally has skill3454/4385 1350 -> 1349 ModAdd "
            + "and EffectStopper 6441/6442/4921/6208; bindings 1319/73/103 are activation parameters, "
            + "not source transformations; unchanged frozen legacy53ac7539 EveFocusedInterdiction "
            + "validates these exact selectors and EveFitting records outside_static_projection "
            + "without adding script target-effect edges to the source graph; independent passive "
            + "804/3601/3602/3617/3648 modify parent module 6, 1074/5561, 73, 554 and 103; "
            + "parent 3615/4894 and hull 3345/3468 remain separate, including the #461 charge1317 mirror; "
            + "frozen legacy parent3380, not 6848/6849, supplies active own-hull 554 -> 552 "
            + "and 854 -> 854 edges, with script3617 independently modifying its 554 input; "
            + "this decision neither implements nor certifies parent3380 own-hull coverage; "
            + "auto-decision #662 / 6220160179 under ARCHITECTURE12.1(6) establishes only these "
            + "two effects as source-only no-static at medium confidence from primary SDE attribution; "
            + "nonempty target modifiers preclude step (5); no Pyfa dispatch or new reference capture "
            + "is claimed; recipient disruption, propulsion shutdown, bubbles, target/lock/range, "
            + "activation/payment/cycles and combat remain excluded; no public API or admission expansion, "
            + "numeric certification or whole-S2 completion is implied";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
