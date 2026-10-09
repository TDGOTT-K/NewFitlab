using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #183 auto-decision6072289604 applies current ARCHITECTURE12.1 step5, medium confidence.
    // Rejected Starbase probes and absent handlers are capture limits, not static measurements.
    private static EffectCoverageStatus MissileEntityStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 missileLaunchingForEntity has no modifierInfo or expression; "
            + "duration 506 and effects.MissileDeployment describe a launch action, not a source modifier; "
            + "complete 1907-bearer audit covers 1894 Entity, 11 Starbase/group417, one Drone and one Celestial; "
            + "14 published bearers include all nine S1 cruise/torpedo/XL batteries and five NPCs; "
            + "unchanged Pyfa v2.68.0 has no Effect569 and falls back to DummyEffect, while frozen legacy "
            + "53ac7539 has no static 569 adapter; neither implements a static transformation, and public "
            + "sources do not describe one; auto-decision #183 / 6072289604 and current 12.1 step5 "
            + "classify whole-effect no-static at medium confidence; both references reject Starbase "
            + "fitting, so genuine paired captures remain unsupported and no fitted battery values are certified; "
            + "506/507/212/645/646/647/858/859/860 are entity launch/payload inputs, not writes by 569; "
            + "separate generic tower effects 1203 (792 -> 645) and 1210 (755 -> 506), installation/online "
            + "901/1022/1023 and ammunition effects remain independent; missile creation, flight, arming, "
            + "expiry, explosion and target application remain separate runtime behavior, with no C3 change";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
