using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Disruption;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class DisruptionCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-tracking-disruption.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(9000000)]
    [InlineData(10000000)]
    [InlineData(20000000)]
    [InlineData(21000000)]
    public void Retry_refresh_and_stop_snapshots_replay_attributes_timers_and_events(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(60000000);
        var hash = sim.StateHash();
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
    public void Disruption_ticks_allocate_zero_and_meet_tick_time_gate()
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
        Assert.True(maximum <= Stopwatch.Frequency, "Tracking disruption tick exceeded one second.");
    }

    [Fact]
    public void Stop_restores_all_three_attributes_and_cancels_future_activations_and_expiry()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<DisruptionApi>(EveModules.Id(EveModule.Disruption));
        var source = session.Definition.Module(0);
        var turret = session.Definition.Module(1);
        var slots = session.Definition.ModuleOf(turret).TurretSlots!;
        sim.AdvanceTo(0);
        Assert.Equal(10000000, api.Read(source).RetryAtUs);
        sim.AdvanceTo(10000000);
        Assert.True(api.Read(source).EffectActive);
        Assert.Equal(521.25 * (1 - .295453125), api.Attribute(turret, slots.Tracking), 12);
        sim.AdvanceTo(21000000);
        Assert.False(api.Read(source).Active || api.Read(source).EffectActive);
        Assert.Equal(521.25, api.Attribute(turret, slots.Tracking));
        Assert.Equal(600, api.Attribute(turret, slots.Optimal));
        Assert.Equal(8062.5, api.Attribute(turret, slots.Falloff));
        Assert.Equal(0, sim.Footprint().PendingEvents);
        sim.AdvanceTo(60000000);
        Assert.Equal(2, api.Read(source).Activations);
    }

    [Fact]
    public void Admission_rejects_uncaptured_mechanisms_and_uses_compiled_capabilities()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        var recipient = input.Ships[1];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, recipient] });
        Assert.False(Admit(source with { DisruptionFit = null }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { FitPath = "med:9" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { StopAtUs = null }] }).Accepted);
        Assert.False(Admit(source with { Position = new(1e6, 0, 0) }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { Ships = [source, recipient with
        { Modules = [recipient.Modules[0] with { Active = true }] }] }).Accepted);
        var changed = Admit(source with { LockRange = 1, CapacitorCapacity = 1e8,
            Modules = [source.Modules[0] with { CycleUs = 1, Range = 1, CapacitorCost = 1e8,
                Disruption = new(-99, -99, -99) }] }).Value!;
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var overridden = new Simulation(changed.Simulation);
        baseline.AdvanceTo(60000000);
        overridden.AdvanceTo(60000000);
        Assert.Equal(baseline.StateHash(), overridden.StateHash());
        Assert.Equal(baseline.DrainEvents(), overridden.DrainEvents());
    }
}
