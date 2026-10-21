using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>#677: one cold loaded Expedition source's static reception, not emission or combat.</summary>
internal static class ExpeditionBurst
{
    internal const int EffectId = 6735;
    internal const string CoverageReason =
        "partial Expedition static self-reception for 89608/89615/89616 with charges89612/89613/89614; "
        + "one cold loaded active source in a ship fit only; source state uses the existing active guard; "
        + "frozen legacy53ac7539 explicit assumed-reception graph and its unchanged DBuff3542233 companion "
        + "adopted at medium confidence under auto-decision #677 / ARCHITECTURE12.1(3); "
        + "location skill3412 reaches6118/6119, group538 reaches1909 by ModAdd, "
        + "hull5796 and location groups538/1122 range54 use PostPercent, skill25863 reaches73; "
        + "location selectors do not require receiver modules online; native stacking metadata is retained; "
        + "generic6737 and independent Expedition skill/hull effects still calculate final source strength; "
        + "native receiver controls use unloaded launchers; loaded-probe final1371 downstream propagation "
        + "is incorrect/uncertified and separately owned by #752; its full negative controls remain preserved; "
        + "Information42527/43554/92455 reception remains unresolved and its numerical path unchanged; "
        + "external/multiple-source reception, fleet/range eligibility, emission/payment/fuel/duration "
        + "lifecycle remain unimplemented runtime behavior; not whole6735 or S2 completion";

    // This family-specific compiler route deliberately does not register a whole-6735 handler.
    // The three Information sources continue through their original numerical path.
    internal static bool TryApply(EdgeSink sink)
    {
        var source = sink.Source;
        if (source.TypeId is not (89608 or 89615 or 89616)
            || source.State != ModuleState.Active || source.Mutation is not null || source.Other < 0
            || sink.Items[FitItems.Hull].CategoryId != 6) return false;
        var charge = sink.Items[source.Other].TypeId;
        if (charge is not (89612 or 89613 or 89614)) return false;
        var sources = 0;
        foreach (var item in sink.Items)
            if (item.Kind == ItemKind.Module && item.GroupId == 1770
                && item.State >= ModuleState.Active && item.Other >= 0) sources++;
        if (sources != 1) return false; // Bound this projection; do not invent multi-source arbitration.

        // Complete pinned declarations have only slots1/2 nonempty. Generic6737 assigns the IDs
        // and multiplies source strengths; no other SDE modifier writes these buff identities.
        // Consume final source operands, not raw charge values or a second skill/hull calculation.
        if (charge == 89613)
            sink.Add(FitItems.Hull, 5796, ModifierOperation.PostPercent, 2469);
        foreach (var item in sink.Items)
        {
            // Native location selectors include offline equipment and mounted charges, not drones
            // in a bay, character skills or the hull. Do not substitute module-only selectors.
            if (!item.InHull) continue;
            if (charge == 89612)
            {
                if (item.Skills.Contains(3412))
                    sink.Add(item.Index, 6118, ModifierOperation.PostPercent, 2469);
                if (item.GroupId == 538)
                    sink.Add(item.Index, 1909, ModifierOperation.ModAdd, 2471);
            }
            else if (charge == 89613)
            {
                if (item.GroupId is 538 or 1122)
                    sink.Add(item.Index, 54, ModifierOperation.PostPercent, 2469);
            }
            else
            {
                if (item.Skills.Contains(3412))
                    sink.Add(item.Index, 6119, ModifierOperation.PostPercent, 2469);
                if (item.Skills.Contains(25863))
                    sink.Add(item.Index, 73, ModifierOperation.PostPercent, 2471);
            }
        }
        return true;
    }
}
