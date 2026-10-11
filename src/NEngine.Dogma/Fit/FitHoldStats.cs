using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

internal static class FitHoldStats
{
    // Pinned SDE 3503375: all ship special*Capacity attributes plus mining/fleet/maintenance capacities.
    // Each uses unit 9 (Volume, m³). The merged mining hold is 1556, not an ore-only hold.
    private static readonly (int Attribute, string Kind)[] Holds =
    [
        (908, "ship_maintenance_bay"), (912, "fleet_hangar"), (1549, "fuel_bay"),
        (1556, "general_mining"), (1557, "gas"), (1558, "mineral"), (1559, "salvage"),
        (1560, "ship"), (1561, "small_ship"), (1562, "medium_ship"), (1563, "large_ship"),
        (1564, "industrial_ship"), (1573, "ammo"), (1646, "command_center"),
        (1653, "planetary_commodities"), (1770, "material_bay"), (1804, "quafe"),
        (2467, "corpse"), (2657, "booster"), (2675, "subsystem"), (3136, "ice"),
        (3227, "asteroid"), (5325, "mobile_depot"), (5646, "colony_resources"), (5944, "expedition"),
    ];

    internal static void Add(CompiledFit fit, Dictionary<int, double> ship, Dictionary<string, double> stats)
    {
        ref readonly var hull = ref fit.Data.Type(fit.Items[FitItems.Hull].TypeId);
        foreach (var (attribute, kind) in Holds)
            if (fit.Data.TryGetTypeAttribute(hull, attribute, out var basis) && basis > 0)
                stats[$"hold.{kind}_m3"] = ship[attribute];
    }
}
