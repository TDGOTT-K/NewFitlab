using NEngine.Data;

namespace NEngine.Host.Fitting;

/// <summary>Scale describes the existing number, not a conversion or a localized display label.</summary>
public sealed record FitStatInfo(string Scale, int? UnitId, CatalogUnitInfo? Unit, FitStatProvenance Provenance);
public sealed record FitStatProvenance(IReadOnlyList<string> Traits,
    IReadOnlyList<FitStatSourceAttribute> SourceAttributes);
public sealed record FitStatSourceAttribute(int AttributeId, string Name, int? UnitId);

/// <summary>Output-only joins to FitStats, FitHoldStats and FitRepairStats. No numeric evaluation.</summary>
internal sealed class FitStatMetadata(StaticData data)
{
    private readonly CatalogNames names = new(data);

    internal IReadOnlyDictionary<string, FitStatInfo> Describe(IEnumerable<string> keys)
    {
        var known = Definitions();
        var result = new Dictionary<string, FitStatInfo>(StringComparer.Ordinal);
        foreach (var key in keys)
            // New producer keys without a reviewed join retain their numeric value, without metadata.
            if (known.TryGetValue(key, out var info)) result.Add(key, info);
        return result;
    }

    private Dictionary<string, FitStatInfo> Definitions()
    {
        var result = new Dictionary<string, FitStatInfo>(StringComparer.Ordinal)
        {
            ["cpu.used"] = Info("tf", 106, ["derived"], 50),
            ["cpu.total"] = Direct("tf", 48),
            ["pg.used"] = Info("MW", 107, ["derived"], 30),
            ["pg.total"] = Direct("MW", 11),
            ["calibration.used"] = Info("count", null, ["derived", "dimensionless"], 1153),
            ["calibration.total"] = Info("count", null, ["direct", "dimensionless"], 1132),
            // Admission resolves physical totals from the hull and accepted passive subsystem effects.
            ["slots.high"] = Info("count", null, ["derived", "dimensionless"], 14, 1374),
            ["slots.med"] = Info("count", null, ["derived", "dimensionless"], 13, 1375),
            ["slots.low"] = Info("count", null, ["derived", "dimensionless"], 12, 1376),
            ["slots.rig"] = Info("count", null, ["direct", "dimensionless"], 1137),
            ["slots.sub"] = Info("count", null, ["direct", "dimensionless"], 1367),
            ["hardpoints.turret"] = Info("count", null, ["derived", "dimensionless"], 102, 1368),
            ["hardpoints.launcher"] = Info("count", null, ["derived", "dimensionless"], 101, 1369),
            ["cap.capacity"] = Direct("GJ", 482),
            // 55 and 479 are milliseconds even though SDE unit 101's display label says "s".
            ["cap.recharge_s"] = Info("s", 123, ["scaled"], 55),
            ["cap.recharge_peak_gj_s"] = Rate("GJ/s", 482, 55),
            ["shield.recharge_peak_hp_s"] = Rate("HP/s", 263, 479),
            // Attribute 37 references SDE Acceleration (11); the output quantity is Speed (10).
            ["speed.max"] = Info("m/s", 10, ["direct"], 37),
            ["align_s"] = Info("s", 123, ["derived", "scaled", "compound"], 70, 4),
            ["signature"] = Direct("m", 552),
            ["lock.range"] = Direct("m", 76),
            ["lock.scanres"] = Direct("mm", 564),
            ["lock.max_targets"] = Info("count", null, ["derived", "dimensionless"], 192),
            ["lock.time_40m_s"] = Info("s", 123, ["derived"], 564),
            ["lock.time_400m_s"] = Info("s", 123, ["derived"], 564),
            ["sensor.radar"] = Direct("points", 208),
            ["sensor.ladar"] = Direct("points", 209),
            ["sensor.magnetometric"] = Direct("points", 210),
            ["sensor.gravimetric"] = Direct("points", 211),
            ["drone.bay_m3"] = Direct("m3", 283),
            ["drone.bandwidth_total_mbit_s"] = Direct("Mbit/s", 1271),
            ["drone.control_range_m"] = Direct("m", 458),
            ["warp.speed_au_s"] = Info("AU/s", 144, ["derived", "compound"], 1281, 600),
            ["cargo.capacity_m3"] = Direct("m3", 38),
            ["repair.armor_hp_s"] = Rate("HP/s", 84, 73),
            ["repair.shield_hp_s"] = Rate("HP/s", 68, 73),
        };
        // Same exact positive-native-ship-hold keys as FitHoldStats; emit only keys present in Stats.
        (int Attribute, string Kind)[] holds =
        [
            (908, "ship_maintenance_bay"), (912, "fleet_hangar"), (1549, "fuel_bay"),
            (1556, "general_mining"), (1557, "gas"), (1558, "mineral"), (1559, "salvage"),
            (1560, "ship"), (1561, "small_ship"), (1562, "medium_ship"), (1563, "large_ship"),
            (1564, "industrial_ship"), (1573, "ammo"), (1646, "command_center"),
            (1653, "planetary_commodities"), (1770, "material_bay"), (1804, "quafe"),
            (2467, "corpse"), (2657, "booster"), (2675, "subsystem"), (3136, "ice"),
            (3227, "asteroid"), (5325, "mobile_depot"), (5646, "colony_resources"), (5944, "expedition"),
        ];
        foreach (var (attribute, kind) in holds) result.Add($"hold.{kind}_m3", Direct("m3", attribute));
        (string Layer, int Hp, int[] Resonances)[] layers =
        [
            ("shield", 263, [271, 274, 273, 272]),
            ("armor", 265, [267, 270, 269, 268]),
            ("hull", 9, [113, 110, 109, 111]),
        ];
        string[] damageTypes = ["em", "thermal", "kinetic", "explosive"];
        foreach (var (layer, hp, resonances) in layers)
        {
            result.Add($"hp.{layer}", Direct("HP", hp));
            for (var i = 0; i < damageTypes.Length; i++)
                // Output is 1-resonance: an absolute fraction (127), NOT inverse percent (108).
                result.Add($"resist.{layer}.{damageTypes[i]}",
                    Info("fraction", 127, ["derived", "dimensionless"], resonances[i]));
        }
        foreach (var damage in damageTypes.Append("omni"))
            result.Add($"ehp.{damage}", Info("HP", 113, ["derived", "compound"]));
        // FitStats + FitDroneStats combine damage channels, multipliers and launch/activation state.
        // No single attribute is the result's identity; these are not static base-value substitutes.
        foreach (var kind in new[] { "turret", "missile", "drone", "total" })
        {
            result.Add($"volley.{kind}", Info("HP", 113, ["derived", "compound"]));
            result.Add($"dps.{kind}", Rate("HP/s"));
        }
        return result;
    }

    private FitStatInfo Direct(string scale, int attribute)
        => Info(scale, UnitId(data.Attribute(attribute)), ["direct"], attribute);

    private FitStatInfo Rate(string scale, params int[] attributes)
        // SDE has no whole HP/s or GJ/s unit: never assemble official labels from fragments.
        => Info(scale, null, ["derived", "scaled", "compound"], attributes);

    private FitStatInfo Info(string scale, int? unitId, string[] traits, params int[] attributes)
    {
        var sources = new FitStatSourceAttribute[attributes.Length];
        for (var i = 0; i < attributes.Length; i++)
        {
            var definition = data.Attribute(attributes[i]);
            sources[i] = new(attributes[i], data.Name(definition), UnitId(definition));
        }
        return new(scale, unitId, unitId is { } id ? new(names.Get(SdeNameKind.Unit, id)) : null,
            new(traits, sources));
    }

    private static int? UnitId(AttributeDef definition) => definition.UnitId >= 0 ? definition.UnitId : null;
}
