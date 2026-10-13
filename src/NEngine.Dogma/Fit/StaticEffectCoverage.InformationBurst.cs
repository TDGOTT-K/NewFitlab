using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Pinned SDE: all six Information/Expedition modules share default 6735 without modifierInfo.
    // Pyfa v2.68.0 eos/effects.py:31247-31266 reads source values and calls fit.addCommandBonus;
    // eos/saveddata/fit.py:596-661,1104-1105 separates their registration from recipient writes.
    // Frozen legacy 53ac75391ce1673a2fb591e676a351d10ef51c26: EveCommandBurst.SourceEffect
    // retains all six sources; EveFitting requires explicit context for loaded active reception.
    // This classification is not an implementation of those receiver writes, including self reception.
    private static EffectCoverageStatus InformationBurstStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 moduleBonusWarfareLinkInfo has no modifierInfo or expression; "
            + "discharge 6, duration 73 and range 54 bind activation inputs, not static source writes; "
            + "complete six-bearer audit retains all published default category7/group1770 modules: "
            + "Information I/II/Presidential 42527/43554/92455 and Expedition I/II/Sisters 89608/89615/89616; "
            + "descriptions specify fleet recipients for sensor/EWAR or probing/hacking bonuses; "
            + "unchanged Pyfa Effect6735 registers calculated values with addCommandBonus for later "
            + "recipient application; frozen legacy validates all six sources and requires explicit "
            + "assume_self_reception context for loaded active self reception; ordinary active captures "
            + "remain unsupported, not passing source-only controls; existing paired inactive Myrmidon I "
            + "and Vulture II references retain source values 13.5/27 and 19.40625/38.8125; "
            + "these two controls do not certify numerical coverage of all six bearers; "
            + "charge 6737, information skill/hull 6778/5575 and independent Expedition modifiers "
            + "remain generic; raw Tech II/faction strength is already 1.25; "
            + "recipient application including self reception, range eligibility, payment and emission "
            + "lifecycle remain unimplemented runtime behavior; source-boundary decision at medium confidence: "
            + "https://github.com/TDGOTT-K/NewFitlab/issues/541#issuecomment-6150898286";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
