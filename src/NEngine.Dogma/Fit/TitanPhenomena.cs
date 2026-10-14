using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Dogma.Fit;

/// <summary>#577: one published generator's static local reception, not area or runtime support.</summary>
internal static class TitanPhenomena
{
    internal const string CoverageReason =
        "partial: single-source static self-reception implemented for published 43658/43660/43662/43664; "
        + "ordinary online has no 6753 writes; active applies four buffs to source hull and eligible fitted modules; "
        + "unchanged pinned Pyfa v2.68.0 Effect6753 and Fit command-bonus receiver adopted at medium confidence "
        + "under auto-decision #577 / 12.1(3); legacy default rejects active, explicit assume_self_reception "
        + "exists but no dual-reference numerical agreement claimed; full SDE 3503375 census has five bearers: "
        + "four published group1815/category7 default6753 with non-default12/16, and unpublished "
        + "47374 bacon_PLACEHOLDER group310/category2 non-default6753 outside S1; no mutation mappings; "
        + "6753 active has no modifierInfo, discharge6/duration73/range54 are source parameters; "
        + "module buffDuration2535 remains independently calculated by generic skill effects 208/6765; "
        + "nearby friendly/hostile recipient buffs include source hull, but external/multiple-source reception, "
        + "range eligibility, activation/capacitor/fuel payment and duration/reactivation lifecycle remain "
        + "unimplemented; overall status retained as unimplemented, not whole-effect or S2 completion";

    internal static EffectCoverageStatus StaticCoverage(out string reason)
    {
        reason = CoverageReason;
        return EffectCoverageStatus.Unimplemented;
    }

    internal static void SelfReception(StaticData data, EdgeSink sink)
    {
        // This is a bounded handler, not admission for the unpublished placeholder or multiple sources.
        // Existing maxGroupFitted=1 admission already limits the four published generators to one.
        if (sink.Source.TypeId is not (43658 or 43660 or 43662 or 43664)) return;
        foreach (var (idAttribute, valueAttribute) in new[] { (2468, 2469), (2470, 2471),
                     (2472, 2473), (2536, 2537) })
        {
            var declared = data.TryGetTypeAttribute(data.Type(sink.Source.TypeId), idAttribute, out var buffId);
            Invariant.Check(declared && buffId is >= 39 and <= 54, "Pinned phenomena buff must be declared");
            var buff = (int)buffId;
            foreach (var attribute in HullAttributes(buff))
                sink.Add(FitItems.Hull, attribute, ModifierOperation.PostPercent, valueAttribute,
                    penalized: buff is not (42 or 48));
            if (buff is not (52 or 53 or 54)) continue;
            foreach (var item in sink.Items)
                if (item.Kind == ItemKind.Module && (buff switch
                    {
                        52 => item.Skills.Contains(3422), // Shield Emission Systems
                        53 => item.Skills.Contains(16069), // Remote Armor Repair Systems
                        _ => item.GroupId is 53 or 74, // Energy / Hybrid Weapon, including capital guns
                    }))
                    sink.Add(item.Index, buff == 52 ? 68 : buff == 53 ? 84 : 54,
                        ModifierOperation.PostPercent, valueAttribute, penalized: true);
        }
    }

    private static int[] HullAttributes(int buff) => buff switch
    {
        39 => [55],
        40 or 50 => [269, 273, 109],
        41 or 49 => [267, 271, 113],
        42 => [265],
        43 or 47 => [268, 272, 111],
        44 or 46 => [270, 274, 110],
        45 => [552],
        48 => [263],
        51 => [37],
        _ => [],
    };
}
