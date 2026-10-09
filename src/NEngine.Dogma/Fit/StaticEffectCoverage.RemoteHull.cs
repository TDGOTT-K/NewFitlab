using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus RemoteHullStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 shipModuleRemoteHullRepairer has no modifierInfo; "
            + "6/73/54/2044 bind fitted source cost/cycle/range, 2116 binds recipient impedance; "
            + "complete nine-bearer audit retains eight published default category7/group585 modules "
            + "and unpublished category66/group1717 type35936, with no dynamic output mapping; "
            + "unchanged Pyfa Effect6185 returns in fitted module context and only queues projected "
            + "recipient hull repair, while frozen legacy EveRepairs reads final source83/6/73/54/2044 "
            + "without 6185 attribute writes; nine genuine online/active pairs cover every published "
            + "variant and legal capital triage, preserving fitted source attributes/statistics; "
            + "independent skill2979/2980 and triage6581 generic writes remain applied; "
            + "auto-decision #187 adopts SDE/legacy triage hull1973=1, retaining Pyfa's raw omission "
            + "under the existing #217 comparison; unpublished35936 has no certified reference route "
            + "and is outside the published inventory; recipient restoration, range application "
            + "and repair lifecycle remain unimplemented C8";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
