using NEngine.Data;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Dogma.Fit;

/// <summary>One cold information source's assumed local reception; no emission or runtime admission.</summary>
internal static class InformationBurst
{
    internal static void SelfReception(StaticData data, EdgeSink sink)
    {
        var source = sink.Source;
        // Targets.EffectLive and the existing attribute guards supply source activation.
        // Generic state admission rejects overload: these sources declare no overload effect.
        if (source.TypeId is not (42527 or 43554 or 92455)
            || source.Mutation is not null || source.Other < 0 || sink.Items[FitItems.Hull].CategoryId != 6)
            return;
        // This is a bounded projection, not a new admission rule or a multiple-source winner policy.
        foreach (var item in sink.Items)
            if (item.Index != source.Index && item.Kind == ItemKind.Module && item.State >= ModuleState.Active
                && (item.GroupId == 1770 && item.Other >= 0 || item.GroupId == 1815)) return;
        var charge = data.Type(sink.Items[source.Other].TypeId);
        if (charge.TypeId is not (42835 or 42836 or 42837)) return;
        // Full SDE3503375 audit: only charge6737 writes these identities. Read the complete package,
        // but consume strengths from the final MODULE slots, retaining every independent source bonus.
        foreach (var (idAttribute, valueAttribute) in new[] { (2468, 2469), (2470, 2471),
                     (2472, 2473), (2536, 2537) })
        {
            var declared = data.TryGetTypeAttribute(charge, idAttribute, out var identity);
            Invariant.Check(declared, "Pinned information charge declares every buff identity");
            var buff = (int)identity;
            if (buff == 0) continue; // An explicitly empty SDE slot, not an unsupported value.
            Invariant.Check(buff is 16 or 17 or 18 or 19 or 26, "Pinned information buff identity");
            foreach (var attribute in HullAttributes(buff))
                sink.Add(FitItems.Hull, attribute, ModifierOperation.PostPercent, valueAttribute);
            if (buff != 17) continue;
            foreach (var item in sink.Items)
            {
                // Native location_group semantics include offline fitted items, not just online modules.
                if (!item.InHull) continue;
                foreach (var attribute in EquipmentAttributes(item.GroupId))
                    sink.Add(item.Index, attribute, ModifierOperation.PostPercent, valueAttribute);
            }
        }
    }

    // Unchanged legacy53ac7539 complete dbuffs3542233: independently versioned companion, not SDE3503375.
    // itemModifiers map to hull; locationGroupModifiers retain their group without online filtering.
    // All five operations are PostPercent. Native target stackability and StackingRules remain authoritative.
    private static int[] HullAttributes(int buff) => buff switch
    {
        16 => [564],
        26 => [76],
        18 => [208, 209, 210, 211],
        19 => [2112, 2113],
        _ => [], // Buff17 has only location_group selectors.
    };

    private static int[] EquipmentAttributes(int group) => group switch
    {
        201 => [54, 238, 239, 240, 241, 2044],
        208 => [54, 309, 566, 2044],
        291 => [54, 349, 351, 547, 596, 767, 847, 848, 2044],
        379 => [54, 554, 2044],
        _ => [],
    };
}
