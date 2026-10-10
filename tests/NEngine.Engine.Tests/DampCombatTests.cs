using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Damp;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Targeting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class DampCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-sensor-damp.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(10000000)]
    [InlineData(19000000)]
    [InlineData(20000000)]
    [InlineData(25000000)]
    public void Retry_live_attributes_cycle_replacement_and_stop_replay_and_fork(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(40000000);
        var hash = sim.StateHash();
        Assert.Equal("FAE682422D5F1FFBF0E6F240A675B8256AC8245671D49BA28A3ABDD852C1C6BA", hash);
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(40000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(40000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    [Fact]
    public void Live_fitted_attributes_drop_the_lock_and_restore_without_reacquisition()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var definition = session.Definition;
        var api = sim.Api<DampApi>(EveModules.Id(EveModule.Damp));
        var fitted = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var locks = sim.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        var source = definition.Ship(0);
        var target = definition.Ship(1);
        sim.AdvanceTo(0);
        Assert.Equal(10000000, api.Read(definition.Module(0)).RetryAtUs);
        Assert.Equal(36562.5, fitted.LockRange(target));
        Assert.True(locks.Contains(target, source));
        sim.AdvanceTo(10000000);
        Assert.Equal(26947.705078125, fitted.LockRange(target));
        Assert.Equal(699.2583984375, fitted.ScanResolution(target), 10);
        Assert.False(locks.Contains(target, source));
        Assert.Equal(EveReason.OutOfRange, locks.Failure(target, source));
        sim.AdvanceTo(20000000);
        Assert.Equal(2, api.Read(definition.Module(0)).Activations);
        Assert.True(api.Read(definition.Module(0)).EffectActive);
        sim.AdvanceTo(25000000);
        Assert.False(api.Read(definition.Module(0)).Active || api.Read(definition.Module(0)).EffectActive);
        Assert.Equal(36562.5, fitted.LockRange(target));
        Assert.Equal(948.75, fitted.ScanResolution(target), 10);
        Assert.Equal(EveReason.TargetNotLocked, locks.Failure(target, source));
    }

    [Fact]
    public void Dynamic_modifier_activation_settlement_and_stop_allocate_zero_within_tick_gate()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(40000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var allocation = new AllocationMeasurement())
        {
            for (var tick = 1; tick <= 40; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1_000_000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "Dampener tick exceeded one second.");
    }

    [Fact]
    public void Fitted_inputs_are_authoritative_and_unobserved_mechanisms_are_rejected()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, input.Ships[1]] });
        Assert.False(Admit(source with { DampFit = null }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { FitPath = "med:9" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0], source.Modules[0]] }).Accepted);
        Assert.False(Admit(source with { Velocity = new(1, 0, 0) }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Kind = ModuleKind.Ecm }] }).Accepted);
        Assert.False(Admit(source with { Position = new(-100000, 0, 0) }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { DampStopAtUs = null }).Accepted);
        var modified = input with
        {
            Ships = input.Ships.Select(s => s with
            {
                LockRange = 1, CapacitorCapacity = 1e8, CapacitorRechargeSeconds = 1,
                Modules = s.Modules.Select(m => m with
                { CycleUs = 1, CapacitorCost = 1e8, Range = 1, Damp = new(-99, -99, 1) }).ToArray(),
            }).ToArray(),
        };
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var changed = new Simulation(CombatAdmission.Compile(modified).Value!.Simulation);
        baseline.AdvanceTo(40000000);
        changed.AdvanceTo(40000000);
        Assert.Equal(baseline.StateHash(), changed.StateHash());
        Assert.Equal(baseline.DrainEvents(), changed.DrainEvents());
    }
}
