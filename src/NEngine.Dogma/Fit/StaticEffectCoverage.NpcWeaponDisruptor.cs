using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #543 / 6151375104: source fitting only, not receiver or native EWAR-drone admission.
    // Pyfa: 075d5c4585b48de6401cb52f74c679c6f994cf19, eos/effects.py Effect6694.
    // Legacy: 53ac75391ce1673a2fb591e676a351d10ef51c26, EveUtilityDrones/EveFitting/NativeEwarDrone.
    private static EffectCoverageStatus NpcWeaponDisruptorStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 npcEntityWeaponDisruptor has no modifierInfo or expressions; "
            + "offensive Target effect binds discharge 6, duration 73, range 54 and resistance 2113; "
            + "these are activation/recipient inputs, not source attribute writes; "
            + "complete six-bearer audit retains all published category18 drones: group639 default6694 "
            + "Praetor/Infiltrator/Acolyte TD and group100 secondary6694/default10 "
            + "Stellate/Immaculate/Torafugu TD; official descriptions identify tracking disruption; "
            + "unchanged Pyfa v2.68.0 Effect6694 returns outside projected context, otherwise applying "
            + "source 767/351/349 to recipient Gunnery tracking/optimal/falloff with range/immunity checks; "
            + "frozen legacy EveUtilityDrones reads final group639 source attributes, while EveFitting "
            + "records outside_static_projection without adding source edges; the hybrid group100 "
            + "default10 path supplies no additional 6694 source transformation; "
            + "auto-decision #543 / 6151375104 under ARCHITECTURE 12.1 classifies source-only no-static "
            + "at medium confidence, not certified numerical captures or receiver coverage; "
            + "independent drone skill/hull modifiers and hybrid attack effect10 remain unchanged; "
            + "all six omit explicit cost6, which is not evidence of free activation; "
            + "legacy NativeEwarDrone is a separate opt-in zero-cost/hard-range experiment for group639, "
            + "not ordinary fitting or a hybrid-drone reference; recipient disruption, resistance, "
            + "target eligibility, payment and EWAR-drone lifecycle remain unimplemented here";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
