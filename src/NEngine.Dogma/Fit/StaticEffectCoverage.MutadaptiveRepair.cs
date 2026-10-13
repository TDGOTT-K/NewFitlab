using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #567 / 6157570933, unchanged ARCHITECTURE12.1(2): source agreement, not spool delivery.
    private static EffectCoverageStatus MutadaptiveRepairStaticCoverage(out string reason)
    {
        reason = "SDE3503375 ShipModuleRemoteArmorMutadaptiveRepairer has no modifierInfo or expressions; "
            + "assistance Target binds discharge6/duration73/range54/resistance2116, no falloff binding; "
            + "unfiltered census is exactly five published category7/group2018 default7166 bearers "
            + "49770/49771/49772/49773/49774, no unpublished bearers or input/result mutation mappings; "
            + "all declare falloff2044=0 and spool2796/2797, Perun49774 uses0.12/1.8 versus0.1/1.5; "
            + "unchanged Pyfa075d5c45 Effect7166 returns outside projected context; projected branch reads "
            + "final source parameters and appends recipient armor repair/spool readouts without source writes; "
            + "frozen legacy53ac7539 EveRepairs/EveMutadaptiveRepair validates and projects final sources, "
            + "records outside_static_projection without7166 edges; its initial_unspooled amount and derived "
            + "completed-cycle table do not rewrite source84; fourteen genuine dual-reference Rodiva/Zarmazd "
            + "controls cover all five variants online/active and T2 overload on both hulls; eight actual "
            + "owned-context Pyfa handler calls; source6/73/84/54/2044/2796/2797 agree, online/active unchanged; "
            + "independent installation12/16, overload3200, skill and hull7168-7173 modifiers remain generic; "
            + "auto-decision #567 / 6157570933 under ARCHITECTURE12.1(2), medium confidence, fitted source only; "
            + "recipient restoration/range/resistance/immunity, runtime ramp, completed-cycle delivery, "
            + "retarget/reset/interruption, payment/timing and lifecycle remain unimplemented here; "
            + "no fitting-admission, recipient, combat or script API expansion, no runtime certification";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
