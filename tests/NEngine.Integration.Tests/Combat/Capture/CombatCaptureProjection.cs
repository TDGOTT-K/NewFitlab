using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NEngine.Core;

namespace NEngine.Integration.Tests.Combat.Capture;

/// <summary>One recorded boundary; doubles are stored as raw 64-bit patterns so text round-trips exactly.</summary>
/// <summary>State at one whole second. Events is the count of frozen events emitted so far (a prefix of the
/// run's single event list), so every boundary also checks how far the event stream has progressed.</summary>
internal sealed record CapturedBoundary(long TimeUs, int Events, CapturedShipState[] Ships,
    CapturedModuleState[] Modules, CapturedRepair[] Repairs);

internal sealed record CapturedShipState(string Id, long Shield, long Armor, long Hull, long Capacitor);

internal sealed record CapturedModuleState(string Id, bool Active, long ReadyAtUs, long? RetryAtUs,
    long Activations, int Ammo, long? ReloadDueUs, int ReloadReserved, int Reserve);

internal sealed record CapturedRepair(string Module, long DueAtUs);

internal sealed record CapturedEvent(long TimeUs, string Kind, string? Source, string? Target, string? Entity,
    long? Amount, string? Reason, string? Cause);

internal static class CombatCaptureProjection
{
    private static readonly HashSet<string> SliceEvents = new(StringComparer.Ordinal)
    {
        "Activated", "ActivationFailed", "AmmunitionConsumed", "WeaponSampled", "TurretResolved", "ReloadStarted",
        "ReloadCompleted", "RepairScheduled", "RepairApplied", "DamageRequested", "DamageAdjusted",
        "LayeredDamageResolved",
    };

    internal static CapturedBoundary At(WorldState world, Simulation simulation, long timeUs, int events)
    {
        var ships = new List<CapturedShipState>();
        var modules = new List<CapturedModuleState>();
        foreach (var s in world.Ships)
        {
            if (s.Destroyed) throw new NotSupportedException("ship destruction is outside the combat slice");
            var layers = s.Defense!.Layers;
            ships.Add(new(s.Id, Bits(s.ShieldRecharge!.At(timeUs)), Bits(layers[1].Hitpoints),
                Bits(layers[2].Hitpoints), Bits(s.CapacitorRecharge!.At(timeUs))));
            foreach (var a in s.Abilities)
                modules.Add(new(s.Id + "/" + a.Id, a.Active, a.ReadyAtUs, a.Retry?.RetryAtUs, a.Activations, a.Ammo,
                    a.Reload.DueAtUs, a.Reload.Reserved, a.Reload.Reserve));
        }
        var repairs = world.Repairs.Where(r => r.Status == "pending")
            .Select(r => new CapturedRepair(r.SourceId + "/" + r.AbilityId, r.DueAtUs)).ToArray();
        return new(timeUs, events, ships.ToArray(), modules.ToArray(), repairs);
    }

    /// <summary>The run's slice events in order; refuses anything outside the slice.</summary>
    internal static List<CapturedEvent> Events(Simulation simulation)
    {
        var events = new List<CapturedEvent>();
        foreach (var e in simulation.Events)
        {
            // LockCompleted at t=0 is the frozen seeding of scenario locks, not slice behavior.
            if (e.Kind == "LockCompleted" && e.TimeUs == 0) continue;
            if (!SliceEvents.Contains(e.Kind)) throw new NotSupportedException("outside the combat slice: " + e.Kind);
            events.Add(new(e.TimeUs, e.Kind, e.SourceId, e.TargetId, e.EntityId,
                e.Amount is double amount ? Bits(amount) : null, e.Reason, e.CauseId));
        }
        return events;
    }

    private static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);
}
