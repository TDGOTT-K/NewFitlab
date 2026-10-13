using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Auto-decision #564 / 6156911719, ARCHITECTURE12.1(3): applicable Pyfa reference, source only.
    // Pyfa075d5c45 Effect6216/Citadel/Module/Fit.addDrain; legacy53ac7539 EveFitting/EveEnergy.
    private static EffectCoverageStatus StructureNeutralizerStaticCoverage(out string reason)
    {
        reason = "SDE3503375 structureEnergyNeutralizerFalloff has no modifierInfo or expressions; "
            + "offensive Target binds discharge6/duration73/range54/falloff2044/resistance2045, "
            + "not source attribute writes; unfiltered census is exactly five published category66/group1329 "
            + "default6216 bearers35924/35925/46575/47330/47332, no unpublished or dynamic input/result mappings; "
            + "all declare amount97/cost6/cycle73/range54/falloff2044, only XL35924/47330 declare2451=15000; "
            + "unchanged Pyfa v2.68.0 Effect6216 returns outside projected context; native Citadel/Fit/Module "
            + "Fortizar controls admit all five with restrictions enabled and preserve declared fitted source "
            + "attributes across online/active; collector traces five actual owned-context handler calls; "
            + "projected branch reads final amount/range/falloff/duration and recipient resistance, "
            + "then Fit.addDrain applies recipient signature reduction and appends drain without source writes; "
            + "frozen legacy53ac7539 rejects category65 hulls/category66 modules and has no6216 implementation; "
            + "that rejection is not a successful no-op or dual-reference capture; auto-decision #564 / "
            + "6156911719 under ARCHITECTURE12.1(3) adopts applicable Pyfa source behavior at medium confidence; "
            + "independent installation12/16 and group modifiers6401/6404/6405/7004 remain unchanged; "
            + "supporting source captures do not increase ne-check cases or certify whole structure fits; "
            + "recipient depletion, range/falloff, signature application, resistance/immunity, eligibility, "
            + "payment, timing and structure lifecycle remain unimplemented here; no API, fitting-admission, "
            + "combat or script expansion, and ordinary neutralizer C6 coverage stays unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
