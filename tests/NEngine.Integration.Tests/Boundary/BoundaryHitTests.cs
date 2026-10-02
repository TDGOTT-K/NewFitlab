using System.Reflection;
using System.Text.Json;
using NEngine.Core;
using Xunit;

namespace NEngine.Integration.Tests.Boundary;

public sealed class BoundaryHitTests
{
    [Fact]
    public void Paid_expiry_is_protected_for_cost_sampling_then_published_as_ended()
    {
        var adapter = Open("paid-effect-renewal");
        adapter.Advance(0);
        var oldIds = adapter.Simulation.World.Effects.Select(e => e.Id).ToArray();
        var oldDue = adapter.Simulation.World.Effects.Select(e => e.ExpiresAtUs).ToArray();
        Assert.All(oldDue, due => Assert.Equal(1_000_000, due));
        Number(10, adapter.Simulation.World.Ships[0].Capacitor);
        adapter.Advance(1_000_000);
        var simulation = adapter.Simulation;
        var payment = Assert.Single(simulation.Events, e => e.Kind == "Activated" && e.TimeUs == 1_000_000);
        Number(10, payment.Amount!.Value);
        Number(0, simulation.World.Ships[0].Capacitor);
        var oldEffects = simulation.World.Effects.Where(e => oldIds.Contains(e.Id)).ToArray();
        Assert.All(oldEffects, e => Assert.Equal("EXPIRED", e.EndReason));
        var starts = simulation.Events.Where(e => e.Kind == "EffectStarted" && e.TimeUs == 1_000_000).ToArray();
        Assert.Equal(2, starts.Length);
        Assert.All(oldEffects, e => Assert.True(e.EndEventSequence > starts[^1].Sequence));
        adapter.Advance(2_000_000);
        Assert.Equal("INSUFFICIENT_CAPACITOR", Assert.Single(simulation.Events,
            e => e.Kind == "ActivationFailed" && e.TimeUs == 2_000_000).Reason);
        Assert.DoesNotContain(simulation.World.Effects, e => e.Status == "active");
    }

    [Fact]
    public void No_ammo_precedes_insufficient_capacitor_in_the_same_renewal()
    {
        var adapter = Open("paid-effect-renewal-no-ammo");
        adapter.Advance(0);
        var ship = adapter.Simulation.World.Ships[0];
        Assert.Equal(0, ship.Abilities[0].Ammo);
        Number(0, ship.Capacitor);
        adapter.Advance(1_000_000);
        Assert.Equal("NO_AMMO", Assert.Single(adapter.Simulation.Events,
            e => e.Kind == "ActivationFailed").Reason);
        Assert.False(ship.Abilities[0].Active);
    }

    [Fact]
    public void Renewal_speed_change_reaches_real_warp_payment_and_departure()
    {
        var adapter = Open("renewal-warp-entry");
        adapter.Advance(0);
        var simulation = adapter.Simulation;
        Number(200, simulation.World.Ships[0].Capabilities!.MaxSpeed);
        Assert.Equal("preparing", Assert.Single(simulation.World.WarpRequests).Status);
        adapter.Advance(1_000_000);
        var request = Assert.Single(simulation.World.WarpRequests);
        Assert.Equal("submitted", request.Status);
        Assert.NotNull(request.Entry);
        Number(100, request.Entry.MaximumSpeed);
        Assert.NotNull(request.EntryPayment);
        Assert.True(request.EntryPayment.Paid);
        var ready = Assert.Single(simulation.Events, e => e.Kind == "WarpEntryReady");
        var departure = Assert.Single(simulation.Events, e => e.Kind == "SpatialDeparture");
        Assert.Equal(1_000_000, ready.TimeUs);
        Assert.Equal(ready.TimeUs, departure.TimeUs);
        Assert.True(ready.Sequence < departure.Sequence);
        Assert.Equal("inTransit", Assert.Single(simulation.World.SpatialTrips).Status);
    }

    [Fact]
    public void Both_teams_observe_before_either_team_action_is_applied()
    {
        var snapshot = Open("two-team-decisions").Advance(0);
        var observations = snapshot.Collections["observations"];
        Assert.Equal(new[] { "A-red", "Z-blue" }, observations.Select(r => r.Fields["team"].Text).ToArray());
        foreach (var row in observations)
        {
            using var observation = JsonDocument.Parse(row.Fields["json"].Text!);
            var contact = Assert.Single(observation.RootElement.GetProperty("contacts").EnumerateArray());
            Assert.Equal("0x0000000000000000", contact.GetProperty("velocity").GetProperty("x").GetString());
        }
        Assert.Equal(new[] { "zeta-red", "alpha-blue" }, snapshot.Collections["events"]
            .Where(r => r.Fields["kind"].Text == "CommandAccepted").Select(r => r.Fields["source"].Text).ToArray());
        Assert.Equal(BitConverter.DoubleToInt64Bits(10), snapshot.Collections["ships"][0].Fields["velocityX"].Bits);
        Assert.Equal(BitConverter.DoubleToInt64Bits(20), snapshot.Collections["ships"][1].Fields["velocityX"].Bits);
    }

    [Fact]
    public void Aoe_destroys_a_ready_missile_before_same_time_impact()
    {
        var adapter = Open("aoe-missile-arrival");
        adapter.Advance(0);
        AdvancePhysics(adapter.Simulation, 1_000_000);
        var missile = Assert.Single(adapter.Simulation.World.Missiles);
        Assert.True(missile.ReadyToImpact);
        Assert.Equal("inFlight", missile.Status);
        adapter.Advance(1_000_000);
        Assert.Equal("destroyed", missile.Status);
        Assert.False(missile.ReadyToImpact);
        Assert.Contains(adapter.Simulation.Events, e => e.Kind == "ProjectileDestroyed" && e.TimeUs == 1_000_000);
        Assert.DoesNotContain(adapter.Simulation.Events, e => e.Kind == "MissileImpacted");
        Number(1000, adapter.Simulation.World.Ships.Single(s => s.Id == "receiver").Hitpoints);
    }

    [Fact]
    public void Aoe_removes_fragile_fuse_candidate_while_a_survivor_detonates()
    {
        var adapter = Open("bomb-fuse-aoe");
        adapter.Advance(0);
        AdvancePhysics(adapter.Simulation, 1_000_000);
        Assert.All(adapter.Simulation.World.Bombs, b => Assert.Equal(adapter.Simulation.World.TimeUs, b.DetonateAtUs));
        Assert.All(adapter.Simulation.World.Bombs, b => Assert.Equal("inFlight", b.Status));
        adapter.Advance(1_000_000);
        var fragile = adapter.Simulation.World.Bombs.Single(b => b.AbilityId == "fragile");
        var survivor = adapter.Simulation.World.Bombs.Single(b => b.AbilityId == "survivor");
        Assert.Equal("destroyed", fragile.Status);
        Assert.Equal("detonated", survivor.Status);
        var detonation = Assert.Single(adapter.Simulation.Events, e => e.Kind == "BombDetonated");
        Assert.Equal(survivor.Id, detonation.EntityId);
        Assert.True(Assert.Single(adapter.Simulation.Events, e => e.Kind == "BombDestroyed").Sequence
            < detonation.Sequence);
        Number(950, adapter.Simulation.World.Ships.Single(s => s.Id == "receiver").Hitpoints);
    }

    [Fact]
    public void Both_lethal_shots_precede_death_and_reload_effect_lock_tail()
    {
        var adapter = Open("mutual-lethal-tail");
        adapter.Advance(0);
        Assert.All(adapter.Simulation.World.Ships, s => Assert.NotNull(s.Abilities.Single(a => a.Id == "reserve")
            .Reload.DueAtUs));
        adapter.Advance(1_000_000);
        var simulation = adapter.Simulation;
        Assert.All(simulation.World.Ships, s =>
        {
            Assert.True(s.Destroyed);
            Number(0, s.Hitpoints);
            Number(9, s.Capacitor);
        });
        var shots = simulation.Events.Where(e => e.Kind == "WeaponSampled" && e.TimeUs == 1_000_000).ToArray();
        var deaths = simulation.Events.Where(e => e.Kind == "ShipDestroyed").ToArray();
        Assert.Equal(new[] { "alpha", "zeta" }, shots.Select(e => e.SourceId).ToArray());
        Assert.Equal(new[] { "zeta", "alpha" }, deaths.Select(e => e.TargetId).ToArray());
        Assert.True(shots[^1].Sequence < deaths[0].Sequence);
        foreach (var kind in new[] { "ReloadCancelled", "EffectEnded", "LockLost" })
        {
            var tail = simulation.Events.Where(e => e.Kind == kind && e.TimeUs == 1_000_000).ToArray();
            Assert.Equal(2, tail.Length);
            Assert.All(tail, e => Assert.True(e.Sequence > deaths[^1].Sequence));
        }
        Assert.All(simulation.World.Effects, e => Assert.Equal("SOURCE_UNAVAILABLE", e.EndReason));
        Assert.All(simulation.World.Ships, s =>
        {
            Assert.Empty(s.Locks);
            Assert.All(s.Abilities, a => Assert.False(a.Active));
            Assert.Null(s.Abilities.Single(a => a.Id == "reserve").Reload.DueAtUs);
        });
    }

    private static OracleBoundaryAdapter Open(string fixture) => new(BoundaryFiles.Read<BoundaryInput>(
        Path.Combine(BoundaryFiles.Root(), "tests", "fixtures", "boundary", fixture + ".input.json")));

    private static void Number(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));

    private static void AdvancePhysics(Simulation simulation, long timeUs) => typeof(Simulation)
        .GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(simulation, [timeUs]);
}
