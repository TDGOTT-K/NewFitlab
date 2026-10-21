using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #675 source audit: original SDE3503375 tables match the source-index manifest hashes.
    // Frozen 53ac7539 EveFitting.cs, blob 26e934078ff1b80c2de4f77cb3894f00c920b731:
    // active 6719 reaches IMPERATIVE_EFFECT_ADAPTER_MISSING; assume_self_reception selects
    // only 6753 or group1770 effects6732..6736. Neither route supplies a PANIC receiver rule.
    // Pyfa v2.68.0's SHA-verified source has no Effect6719; gamedata uses DummyEffect/type=None.
    // Fresh SDE3503375 collector probes reject active PANIC, with and without a hardener.
    // Neither source inspection nor rejected activation supplies reference receiver values.
    private static EffectCoverageStatus PanicStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 moduleBonusIndustrialInvulnerability is active with no modifierInfo; "
            + "discharge 6, duration 2788 and range 54 bind source activation parameters; "
            + "the sole bearer is published category7/group588 type42522, default effect6719, "
            + "with independent slot12 and online16; required skill44067 effects208/6807 "
            + "scale source2535/2788 through the generic compiler, not receiver attributes; "
            + "frozen legacy 53ac7539 rejects active6719 with IMPERATIVE_EFFECT_ADAPTER_MISSING; "
            + "its native assume_self_reception selects only 6753 or group1770 effects6732..6736; "
            + "type42522/default6719 has no applicable receiver dispatch there; "
            + "SHA-verified Pyfa v2.68.0 has no Effect6719; gamedata selects DummyEffect/type=None; "
            + "fresh SDE3503375 captures reject active PANIC alone and with an independent hardener; "
            + "neither rejection implements a receiver no-op, and inactive controls do not certify "
            + "static own-hull shield/motion reception; the type description explicitly specifies "
            + "recipient attribute changes, so ARCHITECTURE12.1(5) does not establish no-static; "
            + "neither reference has an applicable static PANIC receiver implementation; "
            + "ARCHITECTURE12.1(6) requires research for the remaining observable receiver rule; "
            + "own-hull shield/motion values remain unsupported, not inferred from descriptions; "
            + "external/multiple recipients, invulnerability protection and activation gameplay "
            + "remain unimplemented runtime; prior inactive references and independent bonuses are preserved";
        return EffectCoverageStatus.Unimplemented;
    }
}
