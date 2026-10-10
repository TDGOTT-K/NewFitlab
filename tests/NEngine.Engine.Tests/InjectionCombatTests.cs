using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Injection;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class InjectionCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-injection.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(11000000)]
    [InlineData(12000000)]
    [InlineData(24000000)]
    [InlineData(36000000)]
    public void Finite_stock_headroom_and_exhaustion_replay_fixed_state_and_events(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(60000000);
        var hash = sim.StateHash();
        Assert.Equal("7E90744C8B66160FB45194E518923CC8732956C2CD38C7B4F0045A0D34424078", hash);
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(60000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(60000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    [Fact]
    public void Injection_ticks_allocate_zero_and_meet_tick_time_gate()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(60000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var allocation = new AllocationMeasurement())
        {
            for (var tick = 1; tick <= 60; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1_000_000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "Injection tick exceeded one second.");
    }

    [Fact]
    public void Recharge_and_headroom_do_not_refund_charges_or_shorten_the_paid_cycle()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<InjectionApi>(EveModules.Id(EveModule.Injection));
        var cap = sim.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        sim.AdvanceTo(0);
        Assert.Equal(131.25, cap.Amount(session.Definition.Ship(0), 0));
        Assert.Equal(2, api.Read(session.Definition.Module(0)).Ammo);
        sim.AdvanceTo(11000000);
        Assert.True(cap.Amount(session.Definition.Ship(0), 11000000) > 131.25);
        sim.AdvanceTo(24000000);
        var row = api.Read(session.Definition.Module(0));
        Assert.Equal(3, row.Consumed);
        Assert.InRange(row.Applied, 2.75733639847, 2.75733639848);
        Assert.Equal(312.5, row.After);
        Assert.True(row.Active);
        sim.AdvanceTo(36000000);
        row = api.Read(session.Definition.Module(0));
        Assert.False(row.Active);
        Assert.Equal(36000000, row.ReadyAtUs);
        Assert.Equal(3, row.Activations);
        Assert.Equal(0, row.Ammo);
        Assert.Contains(sim.DrainEvents(), e => e.Reason == (int)EveReason.NoAmmo);
    }

    [Fact]
    public void Compiled_fit_is_authoritative_and_reload_or_unfitted_inputs_are_rejected()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var ship = input.Ships[0];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed] });
        Assert.False(Admit(ship with { InjectionFit = null }).Accepted);
        Assert.False(Admit(ship with { Modules = [ship.Modules[0] with { FitPath = "med:9" }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [ship.Modules[0] with { Ammo = 4 }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [ship.Modules[0] with { ReloadReserve = 1 }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [ship.Modules[0] with { AutomaticReload = true }] }).Accepted);
        Assert.False(Admit(ship with { Modules = [ship.Modules[0] with { Target = "alpha" }] }).Accepted);
        var altered = ship with
        {
            CapacitorCapacity = 1e8, CapacitorRechargeSeconds = 1,
            Modules = [ship.Modules[0] with
            {
                CycleUs = 1, CapacitorCost = 1e8, Range = 1e8, AmmoPerActivation = 100,
                ReloadCapacity = 1000, ReloadDurationUs = 1, Injection = new(1e8, 0),
            }],
        };
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var changed = new Simulation(Admit(altered).Value!.Simulation);
        baseline.AdvanceTo(60000000);
        changed.AdvanceTo(60000000);
        Assert.Equal(baseline.StateHash(), changed.StateHash());
        Assert.Equal(baseline.DrainEvents(), changed.DrainEvents());
    }
}
