using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #550 / 6153884647: fitted-source classification, not recipient or runtime coverage.
    // Pyfa: 075d5c4585b48de6401cb52f74c679c6f994cf19, eos/effects.py Effect6424.
    // Legacy: 53ac75391ce1673a2fb591e676a351d10ef51c26, EveDisruption and EveFitting.
    private static EffectCoverageStatus TrackingDisruptorStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 shipModuleTrackingDisruptor has no modifierInfo or expressions; "
            + "offensive Target effect binds source discharge6/duration73/range54/falloff2044 and "
            + "recipient resistance2113, not source attribute writes; complete eight-bearer audit "
            + "retains six published category7/group291 default modules and unpublished32416/32417; "
            + "all require skill3434 and accept script group909; no official dynamic mapping applies; "
            + "official descriptions identify target turret range/tracking disruption; unchanged Pyfa "
            + "v2.68.0 Effect6424 returns outside projected context and otherwise boosts recipient "
            + "Gunnery tracking/optimal/falloff from source767/351/349 with range and immunity checks; "
            + "frozen legacy EveDisruption validates and reads final source parameters, while EveFitting "
            + "records outside_static_projection without source edges; auto-decision #550 / 6153884647 "
            + "under ARCHITECTURE 12.1(2)/(5) classifies source-only no-static at medium confidence; "
            + "independent script3599/3600/3686, overload5754 and skill/hull source modifiers remain generic; "
            + "this verdict adds no numerical capture or recipient implementation; existing #276 "
            + "combat-tracking-disruption retains its stationary single unscripted, in-optimal, unresisted "
            + "inactive-turret receiver and explicit-stop experiment; scripted combat, falloff/resistance/"
            + "immunity, active-turret interactions, multiple sources, motion and mixed mechanisms "
            + "remain outside that captured runtime boundary";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
