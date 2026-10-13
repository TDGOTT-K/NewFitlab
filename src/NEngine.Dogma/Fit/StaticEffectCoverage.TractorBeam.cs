using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus TractorBeamStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 tractorBeamCan has no modifierInfo or expression; discharge 6, "
            + "duration 73 and range 54 bind activation inputs, not static attribute transformations; "
            + "all six published default category7/group650 fitting bearers are retained; "
            + "the two unpublished modules and five category22 deployables remain outside S1 scope; "
            + "unchanged Pyfa v2.68.0 Effect2255 inherits the empty BaseEffect.handler and frozen "
            + "legacy EveTargetingUtility/EveStaticUtilityActivation validates final source 6/73/54/1045 "
            + "then records outside_static_projection without adding attribute edges; "
            + "official descriptions and public salvaging documentation describe pulling targets; "
            + "auto-decision #529 / ARCHITECTURE 12.1(5) classifies no-static at medium confidence, "
            + "not certified numerical captures; independent hull range/velocity bonuses remain generic; "
            + "target eligibility, pulling/motion, payment and lifecycle remain unimplemented runtime";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
