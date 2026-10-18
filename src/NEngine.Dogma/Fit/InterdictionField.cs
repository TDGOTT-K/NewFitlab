using NEngine.Data;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>3380's active own-hull projection, not spatial bubble or focused-target support.
/// The pinned SDE declares Active, so the ordinary effect-state rule controls these edges.
/// Frozen legacy supplies the imperative writes missing from modifierInfo (decision #664).</summary>
internal static class InterdictionField
{
    internal const int EffectId = 3380;

    // Frozen53ac7539 EveInterdictionEmitter.Modifiers, blob ae07c1a8859a1d381ad549032505c0e2405b6652.
    // Read final module slots: in particular, independent script3617 changes the 554 input.
    // Do not transfer the legacy runtime projection's unscripted-only restriction to these static edges.
    internal static void Apply(StaticData data, EdgeSink sink)
    {
        sink.Add(FitItems.Hull, 552, ModifierOperation.PostPercent, 554, penalized: true);
        sink.Add(FitItems.Hull, 854, ModifierOperation.PostAssign, 854, penalized: false);
    }

    internal const string CoverageReason =
        "SDE3503375 warpDisruptSphere is Active, has no modifierInfo and binds source6/73/103; "
        + "all eight published default group899 bearers "
        + "4248/28654/37608/37610/37611/37612/37613/85035 retain their existing fitting admission; "
        + "frozen legacy53ac75391ce1673a2fb591e676a351d10ef51c26 "
        + "EveFitting active dispatch appends EveInterdictionEmitter.Modifiers: "
        + "final module554 -> own hull552 PostPercent, stacking-eligible, and "
        + "final module854 -> own hull854 PostAssign, not stacking-eligible; "
        + "automatic decision #664 adopts this applicable non-known-bad static adapter under "
        + "ARCHITECTURE12.1(3), medium confidence, without requiring dual implementation; "
        + "original source provenance is #662 / 6220160179 and the reproduced adapter blob is "
        + "ae07c1a8859a1d381ad549032505c0e2405b6652; "
        + "source inspection is not a fresh numeric capture or reference agreement claim; "
        + "ordinary Active state gating supplies no3380 edges while offline/online; "
        + "independent script3617 consumes script1227 and modifies module554 before hull application; "
        + "scripts29003/45010 do not remove parent3380 or its assistance assignment; "
        + "hull/skill3468/3345, script3648 and mounted-script4894 remain independent generic effects; "
        + "source companions804/3601/3602/3615 and overload3002 are unchanged; "
        + "coverage is only the parent static source/own-hull projection, not recipient support; "
        + "bubble recipients and focused-script6848/6849 targets remain unimplemented runtime behavior; "
        + "spatial qualification, payment, cycle, range and activation lifecycle are not implemented; "
        + "no public API, admission, references, tolerances, comparison policy or gates are expanded";
}
