using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Neutralizers;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class NeutralizerCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-neutralizer.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(6000000)]
    [InlineData(12000000)]
    [InlineData(24000000)]
    [InlineData(36000000)]
    public void Payment_failures_and_depletion_replay_fixed_state_and_events(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(120000000);
        var hash = sim.StateHash();
        Assert.Equal("F788A2EDA3F36F61680ACE9E7176B87231909DF7217724D7C87821511296844F", hash);
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(120000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(120000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    [Fact]
    public void Neutralization_ticks_allocate_zero_and_meet_tick_time_gate()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(120000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var allocation = new AllocationMeasurement())
        {
            for (var tick = 1; tick <= 120; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1_000_000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "Neutralizer tick exceeded one second.");
    }

    [Fact]
    public void Paid_cycle_is_preserved_on_failure_and_range_failure_stops_without_payment()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<NeutralizerApi>(EveModules.Id(EveModule.Neutralizers));
        var capacitor = sim.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        sim.AdvanceTo(0);
        Assert.Equal(25, capacitor.Amount(session.Definition.Ship(0), 0));
        Assert.Equal(0, capacitor.Amount(session.Definition.Ship(1), 0));
        Assert.Equal(125, api.Read(session.Definition.Module(0)).Applied);
        sim.AdvanceTo(1000000);
        Assert.True(capacitor.Amount(session.Definition.Ship(1), 1000000) > 0);
        sim.AdvanceTo(12000000);
        var row = api.Read(session.Definition.Module(0));
        Assert.Equal(1, row.Activations);
        Assert.Equal(12000000, row.ReadyAtUs);
        Assert.Equal(24000000, row.RetryAtUs);
        Assert.False(api.Read(session.Definition.Module(1)).Active);
        Assert.Equal(0, api.Read(session.Definition.Module(1)).Activations);
        var events = sim.DrainEvents();
        Assert.Contains(events, e => e.TimeUs == 6000000 && e.Reason == (int)EveReason.OutOfRange);
        Assert.Contains(events, e => e.TimeUs == 12000000 && e.Reason == (int)EveReason.InsufficientCapacitor);
        Assert.True(Array.FindIndex(events, e => e.Code == (int)EveEvent.ActivationFailed)
            < Array.FindIndex(events, e => e.Code == (int)EveEvent.EnergyResolved));
    }

    [Fact]
    public void Capabilities_come_from_compiled_fit_and_ignore_caller_numerical_overrides()
    {
        var original = Case.Input.Scenario(Shared.Data);
        var ships = original.Ships.Select(s => s with
        {
            CapacitorCapacity = 1e8, CapacitorRechargeSeconds = 1,
            Modules = s.Modules.Select(m => m with
            {
                CycleUs = 1, Range = 1e8, CapacitorCost = 0, Neutralizer = new(1e8, 0),
            }).ToArray(),
        }).ToArray();
        var baseline = new Simulation(CombatAdmission.Compile(original).Value!.Simulation);
        var altered = new Simulation(CombatAdmission.Compile(original with { Ships = ships }).Value!.Simulation);
        baseline.AdvanceTo(120000000);
        altered.AdvanceTo(120000000);
        Assert.Equal(baseline.StateHash(), altered.StateHash());
        Assert.Equal(baseline.DrainEvents(), altered.DrainEvents());
    }

    [Fact]
    public void Admission_requires_real_distinct_fitted_neutralizers_and_captured_slice()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, input.Ships[1]] });
        Assert.False(Admit(source with { NeutralizerFit = null }).Accepted);
        Assert.False(Admit(source with
        { Modules = [source.Modules[0] with { FitPath = "high:9" }] }).Accepted);
        Assert.False(Admit(source with
        { Modules = [source.Modules[0], source.Modules[1] with { FitPath = "high:0" }] }).Accepted);
        Assert.False(Admit(source with
        { Modules = [source.Modules[0] with { Target = "alpha" }] }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { Ships = input.Ships.Append(source).ToArray() }).Accepted);
    }
}
