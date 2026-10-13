using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #565 / 6157254653, ARCHITECTURE12.1(5); tools/capture/starbase_neutralizer_audit.py reproduces sources.
    private static EffectCoverageStatus StarbaseNeutralizerStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 starbaseEnergyNeutralizerFalloff has no modifierInfo or expressions; "
            + "offensive Target/distribution2 binds duration73, range98 and recipient resistance2045, "
            + "but no discharge or falloff attribute; complete unfiltered census is exactly five "
            + "published category23/group837 default bearers27672/27855/27856/27857/27858, with no "
            + "unpublished bearers or official input/result mutation mappings; all declare cycle73=10000ms, "
            + "range98=250000m and2451/2452=0, but omit6/54/2044; amount97 is1000/1100/1200/1100/1200; "
            + "official descriptions identify neutralizing batteries, not static source writes; "
            + "unchanged Pyfa075d5c45 has no Effect6696 and dispatches DummyEffect.handler/type=None; "
            + "actual Ship/Module/Citadel constructors reject all five Starbase types; frozen legacy "
            + "53ac7539 has no6696/name implementation, rejects category23 hulls/modules and limits "
            + "EveEnergy to6184/6187/6197; auto-decision #565 / 6157254653 applies ARCHITECTURE12.1(5), "
            + "no-static at medium confidence; admission rejection is not a successful numerical no-op "
            + "capture and no fitted battery values are certified; absent discharge does not prove free "
            + "activation, and the effect name does not supply falloff; target drain, payment, cycle/delivery "
            + "timing, distance/falloff, signature/resistance/immunity, targeting and Starbase lifecycle "
            + "remain unsupported by this slice; independent901/1022/1023 and tower/source modifiers, "
            + "ordinary neutralizer C6, sibling effects, fitting/runtime admission and references stay unchanged";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
