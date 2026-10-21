using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // Pinned SDE: all six Information/Expedition modules share default 6735 without modifierInfo.
    // Pyfa v2.68.0 eos/effects.py:31247-31266 reads source values and calls fit.addCommandBonus;
    // eos/saveddata/fit.py:596-661,1104-1105 separates their registration from recipient writes.
    // Frozen legacy 53ac75391ce1673a2fb591e676a351d10ef51c26: EveCommandBurst.SourceEffect
    // retains all six sources; EveFitting requires explicit context for loaded active reception.
    // #676 adds only the Information family's bounded receiver slice; the source-only finding stands.
    private static EffectCoverageStatus InformationBurstStaticCoverage(out string reason)
    {
        reason = "partial: one cold loaded active Information source 42527/43554/92455 has static self-reception "
            + "on its own category6 hull and native location-group fitted items, including offline receivers; "
            + "no additional active loaded command or phenomena source; existing attribute guards supply activation; "
            + "complete charge packages 42835/42836/42837 use buff16/26,17,18/19 and native PostPercent stacking; "
            + "frozen legacy explicit self-reception adopted at medium confidence under 12.1(3), "
            + "auto-decision #676 / 6222164061; 28 genuine unchanged-native full unfiltered controls cover "
            + "all nine source/charge pairs online/active, specialist3352 skill0/III/V, Myrmidon/Vulture, "
            + "all four EWAR groups with offline receivers, two sensor boosters and unloaded states; "
            + "SDE 3503375 moduleBonusWarfareLinkInfo has no modifierInfo or expression; "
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
            + "Expedition 89608/89615/89616 numerical path is unchanged and its receiver slice unresolved here; "
            + "multiple-source, external reception, range/fleet eligibility, payment and emission "
            + "lifecycle remain unimplemented runtime behavior; no combat/admission expansion or whole6735/S2 "
            + "completion; all six weighted references remain S2 residual despite this implemented subset; "
            + "source-boundary decision at medium confidence: "
            + "https://github.com/TDGOTT-K/NewFitlab/issues/541#issuecomment-6150898286";
        return EffectCoverageStatus.Unimplemented;
    }
}
