using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #558 / 6155709073, ARCHITECTURE12.1(2): fitted source only, not recipient capacitor depletion.
    // Pyfa075d5c4585b48de6401cb52f74c679c6f994cf19: Effect6691, saveddata/drone.py, Fit.addDrain.
    // Legacy53ac75391ce1673a2fb591e676a351d10ef51c26: EveUtilityDrones/EveFitting/NativeEcmEnergyDrone.
    private static EffectCoverageStatus EntityEnergyNeutralizerStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 entityEnergyNeutralizerFalloff has no modifierInfo or expressions; "
            + "offensive Target effect binds duration942/range98, NPC activation chance931 and recipient "
            + "resistance2045, but no discharge or falloff attribute; the name does not supply falloff; "
            + "complete unfiltered 211-bearer census retains six published category18 fitting drones: "
            + "22572/23659/23702 group544 default6691 and 92036/92037/92038 group100 secondary6691 "
            + "with default attack10; all declare positive amount97/range98, cycle942=6000ms and chance931=1; "
            + "all omit cost6/falloff2452 and have no official input/result mutation mappings; "
            + "205 unpublished category11 NPCs carry secondary6691 outside S1, without certified fitting "
            + "or runtime coverage; official descriptions identify neutralizer drones or combat chassis "
            + "also housing a neutralizer, not static source writes; unchanged Pyfa v2.68.0 Effect6691 "
            + "returns outside projected context and owned-drone dispatch selects passive effects; "
            + "projected processing reads final source98/97/942 and recipient resistance before addDrain "
            + "records recipient capacitor drain, without source writes; frozen legacy EveUtilityDrones "
            + "validates group544 source metadata and reads final attributes, while EveFitting records "
            + "outside_static_projection without edges; group100 secondary6691 is inactive_state; "
            + "auto-decision #558 / 6155709073 adopts source-only agreement under ARCHITECTURE12.1(2) "
            + "at medium confidence, not new numerical captures; source cost remains unknown, not zero; "
            + "NativeEcmEnergyDrone zero-cost/hard-range behavior is a separate opt-in experiment, "
            + "not an adopted fitting or recipient standard; independent generic source bonuses and "
            + "combat-drone damage remain unchanged; recipient depletion, immunity/resistance, distance/"
            + "falloff, NPC activation probability, payment, timing and drone lifecycle remain unsupported "
            + "by this slice; module C6 coverage, fitting/runtime admission and sibling effects are unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
