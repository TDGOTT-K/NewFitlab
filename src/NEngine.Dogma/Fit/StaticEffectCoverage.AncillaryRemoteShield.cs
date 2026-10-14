using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #573 / 6158323517, unchanged ARCHITECTURE12.1(2): source agreement, not ancillary runtime.
    private static EffectCoverageStatus AncillaryRemoteShieldStaticCoverage(out string reason)
    {
        reason = "SDE3503375 shipModuleAncillaryRemoteShieldBooster has no modifierInfo or expressions; "
            + "assistive Target binds discharge6/duration73/range54/falloff2044/resistance2116; unpublished "
            + "effect row has exactly four published category7/group1697 default6652 bearers41480-41483, "
            + "no unpublished bearers or dynamic input/result mappings; unchanged Pyfa075d5c45 Effect6652 "
            + "returns outside projected context; projected branch reads final source values and appends "
            + "recipient shield repair readouts without source writes; frozen legacy53ac7539 EveFitting/"
            + "EveRepairs/EveAncillaryRepairs validates and projects final sources, records "
            + "outside_static_projection without6652 edges; ancillary armor Bind excludes shield group1697; "
            + "separate passive charge804 writes317 to source6, not6652; legacy selected-charge magazine/"
            + "reload averages are derived readouts, not source attributes or actual repair delivery; "
            + "seventeen genuine dual-reference controls cover all four sizes empty/loaded online/active "
            + "on Bantam/Osprey/Basilisk/Minokawa and loaded large overload, nine actual owned-context "
            + "Pyfa calls; source6/68/73/54/2044/56/128/1795 agree, online/active unchanged, loaded cost0 "
            + "comes from804; independent installation12/16, overload3201, skill/hull and group modifiers "
            + "remain unchanged; separate Minokawa12835 charge67 discrepancy is retained for574, not6652; "
            + "2134/6368/6955 plus medium6953 remain generic; auto-decision #573 / 6158323517 under "
            + "ARCHITECTURE12.1(2), medium confidence, fitted source only; recipient restoration, range, "
            + "resistance/immunity, eligibility, finite charges, payment, reload and timing remain "
            + "unimplemented here; no admission or public API expansion, no whole-S2/runtime claim; "
            + "6651 classification and behavior remain separately scoped in571";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
