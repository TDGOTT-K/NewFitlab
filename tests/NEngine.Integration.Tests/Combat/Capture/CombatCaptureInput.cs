using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NEngine.Core;

namespace NEngine.Integration.Tests.Combat.Capture;

/// <summary>
/// The new engine's external input, read from the frozen assembled world (stand-in for the native static
/// pipeline T112-T115). Plain records so the capture tool needs no new-engine reference. Values only, no
/// rules. Anything outside the slice is refused so a fixture cannot silently widen the slice.
/// </summary>
internal sealed record CapturedShip(string Id, string Team, double[] Position, double[] Velocity,
    double SignatureRadius, double LockRange, double DamageTakenMultiplier,
    double CapacitorCapacity, double CapacitorRechargeSeconds, double Capacitor, double ShieldRechargeSeconds,
    CapturedLayer Shield, CapturedLayer Armor, CapturedLayer Hull, string[] LockedTargets, CapturedModule[] Modules);

internal sealed record CapturedLayer(double Capacity, double Hitpoints, double[] Resonances);

internal sealed record CapturedModule(string Id, string Kind, bool Active, string? Target, double Damage,
    long CycleUs, double Range, double CapacitorCost, double[] Profile, double Tracking, double SignatureResolution,
    double Falloff, int Ammo, int AmmoPerActivation, int ReloadCapacity, long ReloadDurationUs, bool AutomaticReload,
    int ReloadReserve, string? RepairLayer, double RepairAmount, bool RepairAtEnd);

internal sealed record CapturedInput(ulong Seed, CapturedShip[] Ships);

internal static class CombatCaptureInput
{
    internal static CapturedInput From(WorldState world) => new(world.Seed, world.Ships.Select(Ship).ToArray());

    private static CapturedShip Ship(ShipState s)
    {
        var d = s.Defense ?? throw new NotSupportedException("layered defense required");
        var caps = s.Capabilities!;
        CapturedLayer Layer(int i, string name) => new(d.Layers[i].Capacity, d.Layers[i].Hitpoints,
            V(caps.DefenseResonances[name]));
        return new(s.Id, s.Team, V(s.Position), V(s.Velocity), caps.SignatureRadiusMeters!.Value, caps.LockRange,
            caps.DamageTakenMultiplier, s.CapacitorRecharge!.Capacity, s.CapacitorRecharge.RechargeSeconds,
            s.Capacitor, s.ShieldRecharge!.RechargeSeconds, Layer(0, "shield"), Layer(1, "armor"), Layer(2, "hull"),
            s.CompletedLocks.ToArray(), s.Abilities.Select(a => Module(s, a, caps.Abilities[a.Id])).ToArray());
    }

    private static CapturedModule Module(ShipState ship, AbilityState a, AbilityCapabilities stats)
    {
        if (a.Turret is not null && a.Mechanism == "direct" && a.ReloadSettings is { CargoKey: null } r)
        {
            var p = a.DamageProfile!.Normalize();
            return new(a.Id, "turret", a.Active, a.TargetId, stats.Damage, stats.CycleUs, stats.Range,
                stats.CapacitorCost, [p.Em, p.Explosive, p.Kinetic, p.Thermal], stats.Turret!.Tracking,
                stats.Turret.SignatureResolutionMeters, stats.Turret.FalloffMeters, a.Ammo, a.AmmoPerActivation,
                r.Capacity, r.DurationUs, r.Automatic, a.Reload.Reserve, null, 0, false);
        }
        if (a.Mechanism == "repair" && a.Repair is { Targeting: "self", AmountSampling: "activation" } repair)
            return new(a.Id, "localRepair", a.Active, null, 0, stats.CycleUs, stats.Range, stats.CapacitorCost,
                [0, 0, 0, 0], 0, 0, 0, 0, 0, 0, 0, false, 0, repair.Layer, stats.RepairAmount!.Value,
                repair.Timing == "end");
        throw new NotSupportedException($"{ship.Id}/{a.Id}: {a.Mechanism} is outside the combat slice");
    }

    private static double[] V(NEngine.Core.Vec3 v) => [v.X, v.Y, v.Z];
    private static double[] V(DamageVector v) => [v.Em, v.Explosive, v.Kinetic, v.Thermal];
}
