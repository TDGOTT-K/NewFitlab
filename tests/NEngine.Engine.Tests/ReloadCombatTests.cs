using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Turrets;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class ReloadCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-ammo-reload.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(4999999)]
    [InlineData(5000000)]
    [InlineData(14999999)]
    [InlineData(15000000)]
    [InlineData(16000000)]
    [InlineData(26000000)]
    public void Reload_reservations_and_resume_commands_replay_in_same_and_fresh_simulations(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(26000000);
        var hash = sim.StateHash();
        Assert.Equal("0461A3FE9CE675EA077F19C00A7DE7E08DBC942DC215E5EFBC0B55F9E7E11219", hash);
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(26000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(26000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    [Fact]
    public void Reload_and_resume_ticks_allocate_zero_and_meet_the_time_gate()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(26000000);
        var sim = new Simulation(session.Simulation);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var allocation = new AllocationMeasurement())
        {
            for (var tick = 0; tick <= 26; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1_000_000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "Reload tick exceeded one second.");
    }

    [Fact]
    public void Paid_cycle_and_reload_deadlines_preserve_finite_inventory_and_charge_identity()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<TurretApi>(EveModules.Id(EveModule.Turrets));
        var module = session.Definition.Module(0);
        foreach (var time in Case.ObserveAtUs)
        {
            sim.AdvanceTo(time);
            var row = api.Read(module);
            Assert.Equal(10, row.Ammo + row.Reserve + row.Reserved + row.Consumed);
            Assert.Equal(185, session.Definition.Modules[0].ReloadChargeTypeId);
            if (time is >= 5000000 and < 15000000)
            {
                Assert.Equal(7, row.Reserved);
                Assert.Equal(15000000, row.ReloadDueUs);
                Assert.Equal(3, row.Activations);
                Assert.False(row.Active);
            }
            if (time == 15000000)
            {
                Assert.Equal(7, row.Ammo);
                Assert.Equal(-1, row.ReloadDueUs);
                Assert.False(row.Active);
            }
            if (time == 16000000) Assert.Equal(4, row.Activations);
        }
        Assert.Equal(10, api.Read(module).Consumed);
        Assert.False(api.Read(module).Active);
        var events = sim.DrainEvents();
        Assert.Equal(2, events.Count(e => e.Code == (int)EveEvent.CommandAccepted));
        Assert.Equal(4, events.Count(e => e.Code == (int)EveEvent.CommandRejected));
        Assert.Contains(events, e => e.Reason == (int)EveReason.CycleInProgress && e.TimeUs == 1000000);
        Assert.Contains(events, e => e.Reason == (int)EveReason.ReloadInProgress && e.TimeUs == 6000000);
        Assert.Contains(events, e => e.Reason == (int)EveReason.ReloadInProgress && e.TimeUs == 10000000);
        Assert.Contains(events, e => e.Reason == (int)EveReason.NoReserveAmmo && e.TimeUs == 26000000);
    }

    [Fact]
    public void Compiled_fit_overrides_capability_evidence_and_rejects_unbound_or_mixed_inputs()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var ship = input.Ships[0];
        var module = ship.Modules[0];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, input.Ships[1]] });
        Assert.False(Admit(ship with { ReloadFit = null }).Accepted);
        Assert.False(Admit(ship with { Modules = [module with { FitPath = "high:9" }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [module with { Ammo = 201 }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [module with { ReloadReserve = -1 }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [module with { AutomaticReload = true }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [module with { Kind = ModuleKind.Missile }] }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { ReloadCommands = null }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { ReloadCommands = [
            new(5, "alpha", module.Id, ReloadCommandKind.Reload)] }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { ReloadCommands = [
            new(5000000, "zeta", module.Id, ReloadCommandKind.Reload)] }).Accepted);
        var altered = ship with
        {
            CapacitorCapacity = 1e8, CapacitorRechargeSeconds = 1, SignatureRadius = 1e8, LockRange = 1e8,
            Modules = [module with
            {
                Damage = 1e8, CycleUs = 1, CapacitorCost = 1e8, Range = 1e8, Tracking = 1e8,
                SignatureResolution = 1, Falloff = 1, AmmoPerActivation = 100, ReloadCapacity = 1,
                ReloadDurationUs = 1, ReloadChargeTypeId = 0, Profile = new(1, 0, 0, 0),
            }],
        };
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var changed = new Simulation(Admit(altered).Value!.Simulation);
        baseline.AdvanceTo(26000000);
        changed.AdvanceTo(26000000);
        Assert.Equal(baseline.StateHash(), changed.StateHash());
        Assert.Equal(baseline.DrainEvents(), changed.DrainEvents());
    }
}
