using NEngine.Data;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>One activating PANIC source's static own-Rorqual reception, not runtime protection.</summary>
internal static class Panic
{
    internal const int EffectId = 6719;

    internal const string CoverageReason =
        "partial: single-source static own-hull shield/motion reception implemented for 42522/default6719 "
        + "on its own Rorqual28352; offline/online have no 6719 writes; active multiplies four shield "
        + "resonances by 0.0001, recharge duration by 0.1, mass by 2, maxVelocity by 0.5 "
        + "and scanResolution by 0.25 through existing state guards and attribute programs; "
        + "auto-decision #675/comment6309052972 under unchanged ARCHITECTURE12.1(6), medium confidence, "
        + "adopts CCP Mining Foreman Revolution's primary numerical bonuses, not a reference capture; "
        + "SDE3503375 sole bearer42522 category7/group588 has independent12/16 and no6719 modifierInfo; "
        + "discharge6/duration2788/range54 remain source bindings; independent skill44067 effects208/6807 "
        + "scale source2535/2788 through the generic compiler, not receiver attributes; "
        + "frozen legacy53ac7539 rejects active6719 with IMPERATIVE_EFFECT_ADAPTER_MISSING; "
        + "native assume_self_reception selects6753 or group1770 effects6732..6736, not PANIC; "
        + "pinned Pyfa075d5c45 has no Effect6719, uses DummyEffect/type=None and rejects active PANIC; "
        + "neither rejection is a receiver no-op; active reference gap and inactive controls remain; "
        + "external/multiple recipients, runtime invulnerability/damage suppression, fuel, eligibility, "
        + "timing, burnout, warp and industrial-core behavior remain unimplemented; "
        + "no public API/admission expansion or new duration/stacking rules; "
        + "overall status remains unimplemented, not whole runtime PANIC or S2 completion";

    // Numerical authority: issue675/comment6309052972, unchanged ARCHITECTURE12.1(6).
    // CCP primary source: https://www.eveonline.com/news/view/mining-foreman-revolution
    /// <summary>CCP's percentage bonuses are multiplicative contributions to existing fitted values.
    /// They are not assignments to absolute resistances or copies of source duration parameters.</summary>
    internal static void SelfReception(StaticData data, EdgeSink sink)
    {
        // Bound the projection, not gameplay admission or activation eligibility.
        if (sink.Source.TypeId != 42522 || sink.Items[FitItems.Hull].TypeId != 28352) return;
        Multiply(271, 0.0001); // shield EM damage resonance: +99.99% resistance
        Multiply(272, 0.0001); // shield explosive damage resonance
        Multiply(273, 0.0001); // shield kinetic damage resonance
        Multiply(274, 0.0001); // shield thermal damage resonance
        Multiply(479, 0.1);    // shield recharge duration: -90%
        Multiply(4, 2);        // mass: +100%
        Multiply(37, 0.5);     // maximum velocity: -50%
        Multiply(564, 0.25);   // scan resolution: -75%

        // Constants are formula operands, preserving source item/effect attribution without fake SDE slots.
        // The compiler supplies ordinary Active guards and existing stacking policy; no special lifecycle,
        // penalty override or invented interaction between multiple PANIC sources is introduced here.
        void Multiply(int attribute, double factor) => sink.AddFormula(FitItems.Hull, attribute,
            ModifierOperation.PostMultiply, [new(FormulaOp.Constant, factor)]);
    }
}
