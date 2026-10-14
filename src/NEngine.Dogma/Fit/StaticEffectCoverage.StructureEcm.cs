using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #584 / 6160307896, locked ARCHITECTURE12.1(3), applicable Pyfa source path only.
    private static EffectCoverageStatus StructureEcmStaticCoverage(out string reason)
    {
        reason = "SDE3503375 structureModuleEffectECM has no modifierInfo or expressions; offensive Target "
            + "binds discharge6/duration73/range54/falloff2044/resistance2253 and distribution1, not source writes; "
            + "complete unfiltered census is three published category66/group1332 default6685 bearers "
            + "35940/46577/47338, without dynamic input/result mappings; unchanged Pyfa v2.68.0/075d5c45 "
            + "Effect6685 returns outside projected context; native Citadel/Fit/Module Fortizar controls "
            + "with restrictions enabled retain all fitted source attributes across seven online/active pairs: "
            + "all three variants and T2 with each of four legal scripts, tracing seven owned-context calls; "
            + "frozen legacy53ac7539 rejects category65 hulls/category66 modules and has no6685 implementation; "
            + "this is not a successful legacy no-op or dual-reference agreement; auto-decision #584 / "
            + "6160307896 adopts applicable Pyfa source behavior at medium confidence under12.1(3); "
            + "installation13/16, skill/rig6400/6406/6407 and script6322/6323/6324/6325 remain independent; "
            + "native supporting captures add no ne-check cases and do not certify whole structure fits; "
            + "recipient jam probability/duration/immunity/resistance, targeting, range, payment and lifecycle "
            + "remain outside this slice; no admission, public API or combat expansion, and ordinary ECM C7 "
            + "coverage remains unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
