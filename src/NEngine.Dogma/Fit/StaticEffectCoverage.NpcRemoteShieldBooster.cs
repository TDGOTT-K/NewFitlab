using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #554 / 6154478460, ARCHITECTURE 12.1(2): fitted source only, not recipient repair.
    // Pyfa075d5c4585b48de6401cb52f74c679c6f994cf19: eos/effects.py Effect6688, saveddata/drone.py.
    // Legacy53ac75391ce1673a2fb591e676a351d10ef51c26: EveUtilityDrones/EveFitting/NativeRepairDrone.
    private static EffectCoverageStatus NpcRemoteShieldBoosterStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 npcEntityRemoteShieldBooster has no modifierInfo or expressions; "
            + "assistive Target effect binds discharge6/duration73/range54 and recipient resistance2116, "
            + "not source attribute transformations; complete unfiltered bearer census retains exactly "
            + "six published category18/group640 light/medium/heavy Shield Maintenance Bot I/II drones: "
            + "22765/23717/23719/28199/28203/28207, each with sole/default6688; "
            + "all explicitly declare cost6=0, cycle73=5000ms, positive shieldBonus68 and range54; "
            + "official descriptions identify Shield Maintenance Drone; unchanged Pyfa v2.68.0 "
            + "Effect6688 returns outside projected context, otherwise checking recipient assistance "
            + "and range before appending source68/73 to recipient shield repair readouts; "
            + "owned-drone dispatch selects passive effects, so deployment does not apply6688 to its owner; "
            + "frozen legacy EveUtilityDrones validates the default role and reads final fitted source "
            + "attributes while EveFitting records outside_static_projection without source edges; "
            + "auto-decision #554 / 6154478460 under ARCHITECTURE12.1(2) adopts their source-only "
            + "no-static agreement at medium confidence, without certifying new numerical captures; "
            + "independent source skill/hull/module modifiers remain generic; NativeRepairDrone is a "
            + "separate gated shared-remote-timing/no-owner runtime experiment, not ordinary fitting; "
            + "recipient HP delivery, resistance/immunity, target eligibility, range, payment, timing, "
            + "ownership and drone lifecycle remain unimplemented here; existing module6186 C8 coverage "
            + "and sibling effects remain unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
