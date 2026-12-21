using System;
using System.Collections.Generic;
using NEngine.Kernel.Determinism;

namespace NEngine.Dogma.Fit;

/// <summary>Derived stats: pure functions of final attributes. Names and definitions follow cases/README.md.</summary>
internal static class FitStats
{
    private const int CategoryShip = 6, CategoryStructure = 65;
    private const int Cpu = 50, Power = 30, CpuOutput = 48, PowerOutput = 11, UpgradeCost = 1153,
        UpgradeCapacity = 1132, ShieldHp = 263, ArmorHp = 265, HullHp = 9, CapCapacity = 482, Recharge = 55,
        MaxVelocity = 37, Agility = 70, Mass = 4, Signature = 552, LockRange = 76, ScanRes = 564, MaxLocked = 192,
        Radar = 208, Ladar = 209, Magnetometric = 210, Gravimetric = 211, ShieldRecharge = 479,
        BaseWarpSpeed = 1281, WarpSpeedMultiplier = 600,
        DroneCapacity = 283, DroneBandwidth = 1271, DroneControlDistance = 458, CargoCapacity = 38;

    private static readonly (string Layer, int Hp, int[] Resonances)[] Layers =
    [
        ("shield", ShieldHp, [271, 274, 273, 272]),
        ("armor", ArmorHp, [267, 270, 269, 268]),
        ("hull", HullHp, [113, 110, 109, 111]),
    ];

    private static readonly string[] DamageTypes = ["em", "thermal", "kinetic", "explosive"];

    public static Dictionary<string, double> Compute(CompiledFit fit,
        IReadOnlyDictionary<string, Dictionary<int, double>> items, List<FitIssue> issues)
    {
        var ship = items["ship"];
        double Ship(int a) => ship.GetValueOrDefault(a);
        var stats = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["cpu.used"] = Sum(fit, items, Cpu, onlineOnly: true),
            ["cpu.total"] = Ship(CpuOutput),
            ["pg.used"] = Sum(fit, items, Power, onlineOnly: true),
            ["pg.total"] = Ship(PowerOutput),
            ["calibration.used"] = Sum(fit, items, UpgradeCost, onlineOnly: false),
            ["calibration.total"] = Ship(UpgradeCapacity),
            // Report admission limits, not free positions or the nullable declarations in the hull catalog.
            ["slots.high"] = fit.Layout[Rack.High],
            ["slots.med"] = fit.Layout[Rack.Med],
            ["slots.low"] = fit.Layout[Rack.Low],
            ["slots.rig"] = fit.Layout[Rack.Rig],
            ["slots.sub"] = fit.Layout[Rack.Sub],
            ["hardpoints.turret"] = fit.Layout.Turret,
            ["hardpoints.launcher"] = fit.Layout.Launcher,
            ["cap.capacity"] = Ship(CapCapacity),
            ["cap.recharge_s"] = Ship(Recharge) / 1000,
            ["cap.recharge_peak_gj_s"] = 2.5 * ship[CapCapacity] / (ship[Recharge] / 1000),
            ["shield.recharge_peak_hp_s"] = 2.5 * ship[ShieldHp] / (ship[ShieldRecharge] / 1000),
            ["speed.max"] = Ship(MaxVelocity),
            ["align_s"] = -Math.Log(0.25) * Ship(Agility) * Ship(Mass) / 1_000_000,
            ["signature"] = Ship(Signature),
            ["lock.range"] = Ship(LockRange),
            ["lock.scanres"] = Ship(ScanRes),
            ["lock.max_targets"] = Math.Min(Ship(MaxLocked), items["char"].GetValueOrDefault(MaxLocked)),
            ["sensor.radar"] = Ship(Radar),
            ["sensor.ladar"] = Ship(Ladar),
            ["sensor.magnetometric"] = Ship(Magnetometric),
            ["sensor.gravimetric"] = Ship(Gravimetric),
            ["drone.bay_m3"] = Ship(DroneCapacity),
            ["drone.bandwidth_total_mbit_s"] = Ship(DroneBandwidth),
        };
        // Pyfa Ship/Citadel extraAttributes.droneControlRange corresponds to final character 458, not a sum.
        if (fit.Items[FitItems.Hull].CategoryId is CategoryShip or CategoryStructure
            && items["char"].TryGetValue(DroneControlDistance, out var controlRange))
            stats["drone.control_range_m"] = controlRange;
        // Ship fitting statistics exclude structure storage.
        if (fit.Items[FitItems.Hull].CategoryId == CategoryShip)
        {
            stats["warp.speed_au_s"] = ship[BaseWarpSpeed] * ship[WarpSpeedMultiplier];
            stats["cargo.capacity_m3"] = Ship(CargoCapacity);
            FitHoldStats.Add(fit, ship, stats);
            AddLockTimes(Ship(ScanRes), stats);
        }
        var ehp = 0.0;
        foreach (var (layer, hp, resonances) in Layers)
        {
            stats[$"hp.{layer}"] = Ship(hp);
            var average = 0.0;
            for (var i = 0; i < 4; i++)
            {
                stats[$"resist.{layer}.{DamageTypes[i]}"] = 1 - Ship(resonances[i]);
                average += Ship(resonances[i]) / 4;
            }
            ehp += Ship(hp) / average;
        }
        stats["ehp.omni"] = ehp;
        // The resonance arrays use the same explicit EM, thermal, kinetic, explosive order.
        for (var i = 0; i < DamageTypes.Length; i++)
        {
            var singleDamageEhp = 0.0;
            foreach (var (_, hp, resonances) in Layers)
                singleDamageEhp += ship[hp] / ship[resonances[i]];
            stats[$"ehp.{DamageTypes[i]}"] = singleDamageEhp;
        }
        TurretOutput(fit, items, out var dps, out var volley);
        stats["dps.turret"] = dps;
        stats["volley.turret"] = volley;
        MissileOutput(fit, items, out dps, out volley);
        stats["dps.missile"] = dps;
        stats["volley.missile"] = volley;
        FitDroneStats.Output(fit, items, issues, out dps, out volley);
        stats["dps.drone"] = dps;
        stats["volley.drone"] = volley;
        stats["dps.total"] = stats["dps.turret"] + stats["dps.missile"] + dps;
        stats["volley.total"] = stats["volley.turret"] + stats["volley.missile"] + volley;
        FitRepairStats.Add(fit, items, stats);
        return stats;
    }

    internal static void AddLockTimes(double scan, Dictionary<string, double> stats)
    {
        if (!(scan > 0 && scan <= 1e9)) return;
        // asinh(r) = log(r + sqrt(r*r + 1)); these two fixed positive radii need no general branch.
        var small = DetMath.Log(40 + DetMath.Sqrt(40 * 40 + 1));
        var large = DetMath.Log(400 + DetMath.Sqrt(400 * 400 + 1));
        var time40 = 40000 / scan / (small * small);
        var time400 = 40000 / scan / (large * large);
        // Admit the pair together using unrounded seconds, without a fallback or clamp.
        if (!(time40 >= 0.001 && time40 <= 1800 && time400 >= 0.001 && time400 <= 1800)) return;
        stats["lock.time_40m_s"] = time40;
        stats["lock.time_400m_s"] = time400;
    }

    private static void TurretOutput(CompiledFit fit,
        IReadOnlyDictionary<string, Dictionary<int, double>> items, out double dps, out double volley)
    {
        dps = 0;
        volley = 0;
        foreach (var item in fit.Items)
        {
            if (item.OutputKind != WeaponOutputKind.Turret
                || item.State < ModuleState.Active || item.Other < 0) continue;
            var module = items[item.Path!];
            var charge = items[fit.Items[item.Other].Path!];
            var damage = module[64] * (charge.GetValueOrDefault(114) + charge.GetValueOrDefault(116)
                + charge.GetValueOrDefault(117) + charge.GetValueOrDefault(118));
            volley += damage;
            dps += damage / (module[51] / 1000);
        }
    }

    private static void MissileOutput(CompiledFit fit,
        IReadOnlyDictionary<string, Dictionary<int, double>> items, out double dps, out double volley)
    {
        dps = 0;
        volley = 0;
        foreach (var item in fit.Items)
        {
            if (item.OutputKind != WeaponOutputKind.Missile
                || item.State < ModuleState.Active || item.Other < 0) continue;
            var module = items[item.Path!];
            var charge = items[fit.Items[item.Other].Path!];
            // Dogma keeps the character scalar separate; captures fold it into charge HP (quirks.json).
            var damage = items["char"][212] * (charge.GetValueOrDefault(114) + charge.GetValueOrDefault(116)
                + charge.GetValueOrDefault(117) + charge.GetValueOrDefault(118));
            volley += damage;
            dps += damage / (module[51] / 1000);
        }
    }

    public static void CheckResources(CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> items,
        List<FitIssue> issues)
    {
        var ship = items["ship"];
        void Over(string code, double used, int total)
        {
            if (used > ship.GetValueOrDefault(total))
                issues.Add(new(IssueSeverity.Warning, code, "ship", $"{used} used of {ship.GetValueOrDefault(total)}"));
        }
        Over("CPU_OVERLOAD", Sum(fit, items, Cpu, true), CpuOutput);
        Over("POWER_OVERLOAD", Sum(fit, items, Power, true), PowerOutput);
        Over("CALIBRATION_OVERLOAD", Sum(fit, items, UpgradeCost, false), UpgradeCapacity);
    }

    private static double Sum(CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> items,
        int attribute, bool onlineOnly)
    {
        var total = 0.0;
        foreach (var item in fit.Items)
            if (item.Kind == ItemKind.Module && (!onlineOnly || item.State >= ModuleState.Online))
                total += items[item.Path!].GetValueOrDefault(attribute);
        return total;
    }
}
