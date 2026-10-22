using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Dogma.Fit;

/// <summary>#670: one loaded armor command source's static self reception, not fleet/runtime support.</summary>
internal static class ArmorCommandBurst
{
    internal const string CoverageReason =
        "partial bounded static self-reception #670: single-source receiver edges for published "
        + "42526/43552/88263, loaded armor charges 42832/42833/42834 and a ship hull; "
        + "6732 consumes final source 2469, without duplicating generic 6737/6776/5572; "
        + "buff13 selects hull267/268/269/270, buff14 selects fitted modules requiring3393/16069/24568 "
        + "for6/73 including offline recipients, buff15 selects hull265; native stacking metadata applies; "
        + "frozen legacy53ac7539 explicit assume_self_reception and complete DBuff3542233 definitions "
        + "adopted at medium confidence under12.1(3), not ordinary active rejection as a no-op control; "
        + "26 generated legacy controls via tools/capture/armor_burst_self.py cover all bearers/charges, "
        + "online/active loaded and offline/active unloaded sources, strength skill11569 at0/III/V, "
        + "Damnation hull and armor stacking; loaded/offline legacy charge participation conflicts "
        + "with349 parent-online ruling and is not certified by these numerical controls; "
        + "local/remote repair and offline receivers are measured; capital repair selector24568 is "
        + "definition-audited only, not numerically certified; retained #17 inactive references unchanged; "
        + "external/multiple or mixed command/phenomena sources, fleet/range eligibility, activation, "
        + "payment, fuel and duration lifecycle remain unimplemented; no admission/API expansion; "
        + "overall unimplemented, all three weighted references remain residual, not whole-S2 completion";

    internal static EffectCoverageStatus StaticCoverage(out string reason)
    {
        reason = CoverageReason;
        return EffectCoverageStatus.Unimplemented;
    }

    internal static void SelfReception(StaticData data, EdgeSink sink)
    {
        if (sink.Source.TypeId is not (42526 or 43552 or 88263)
            || sink.Items[FitItems.Hull].CategoryId != 6 || sink.Source.Other < 0) return;
        // Count actual loaded activating sources, not installed inactive modules. No strongest-source rule.
        var sources = 0;
        foreach (var item in sink.Items)
        {
            if (item.Kind != ItemKind.Module) continue;
            foreach (var effect in data.TypeEffects(data.Type(item.TypeId)))
                if ((effect.EffectId is >= 6732 and <= 6736 && item.Other >= 0 || effect.EffectId == 6753)
                    && Targets.EffectLive(data.Effect(effect.EffectId), item)) sources++;
        }
        if (sources != 1) return;
        var charge = sink.Items[sink.Source.Other];
        if (charge.TypeId is not (42832 or 42833 or 42834)) return;
        // Complete pinned charge census: one nonzero ID in slot1, the other three slots are zero.
        // Read the actual admitted charge's dispatch key; 6737 alone transforms the source value.
        var declared = data.TryGetTypeAttribute(data.Type(charge.TypeId), 2468, out var id);
        Invariant.Check(declared && id is 13 or 14 or 15, "Pinned armor charge buff must be declared");
        var buff = (int)id;
        if (buff == 14)
        {
            foreach (var item in sink.Items)
                if (item.Kind == ItemKind.Module
                    && (item.Skills.Contains(3393) || item.Skills.Contains(16069) || item.Skills.Contains(24568)))
                {
                    Add(item.Index, 6);
                    Add(item.Index, 73);
                }
        }
        else if (buff == 15) Add(FitItems.Hull, 265);
        else
            foreach (var attribute in new[] { 267, 268, 269, 270 }) Add(FitItems.Hull, attribute);

        void Add(int item, int attribute) =>
            sink.Add(item, attribute, ModifierOperation.PostPercent, 2469, penalized: true);
    }
}
