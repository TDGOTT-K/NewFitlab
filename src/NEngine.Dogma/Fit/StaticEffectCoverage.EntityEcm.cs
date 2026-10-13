using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #561 / 6156505107, ARCHITECTURE12.1(2)/(5): source-only verdict, not recipient ECM support.
    // Pyfa075d5c4585b48de6401cb52f74c679c6f994cf19: Effect6695, Drone dispatch, Fit.addProjectedEcm.
    // Legacy53ac75391ce1673a2fb591e676a351d10ef51c26: EveUtilityDrones/EveFitting/NativeEcmEnergyDrone.
    private static EffectCoverageStatus EntityEcmStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 entityECMFalloff has no modifierInfo or expressions; offensive Target "
            + "binds duration929/range936, NPC activation chance930, recipient resistance2253 and "
            + "distribution1, but no discharge or falloff attribute; the name does not supply falloff; "
            + "complete unfiltered 95-bearer census retains six published category18 drones: "
            + "23473/23705/23707 group639 sole/default6695 and 92039/92040/92041 group100 secondary6695 "
            + "with default attack10; all declare positive range936 and racial strengths238/239/240/241, "
            + "cycle929=20000ms, chance930=1 and jamDuration2822=5000ms; group639 declares unbound6=1, "
            + "group100 omits6; no bearer has official input/result mutation mappings; published drones "
            + "omit2044/2452; 89 unpublished category11 NPCs remain outside S1 without certified fitting: "
            + "2909/3526/50177 default6695, the other86 secondary6695; official descriptions identify ECM "
            + "drones or combat chassis also housing ECM, not static source writes; unchanged Pyfa v2.68.0 "
            + "Effect6695 returns outside projected context and owned-drone dispatch selects passive "
            + "effects; its projected branch reads final range936/racial strength and recipient immunity/"
            + "resistance, then addProjectedEcm appends recipient strength without source writes; frozen "
            + "legacy EveUtilityDrones validates/reads final group639 source values; EveFitting records "
            + "outside_static_projection without edges, or inactive_state for group100 secondary6695; "
            + "auto-decision #561 / 6156505107 adopts source agreement under ARCHITECTURE12.1(2), with "
            + "no-modifier/no-static-reference NPC exclusion under12.1(5), at medium confidence; this is "
            + "not a numerical capture; source cost remains unknown, not unbound6 or zero; the separate "
            + "NativeEcmEnergyDrone zero-cost/hard-range/attribute2822-jam experiment is not an adopted "
            + "fitting or recipient standard; independent generic source bonuses and combat-drone damage "
            + "stay unchanged; target locks, jam probability/duration, immunity/resistance, distance/"
            + "falloff, NPC activation, payment, timing and drone lifecycle remain unsupported by this "
            + "slice; module C7 coverage, fitting/runtime admission and sibling effects are unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
