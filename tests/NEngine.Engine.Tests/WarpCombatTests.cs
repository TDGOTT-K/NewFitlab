using System.Diagnostics;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Warp;
using NEngine.Rules.Eve.Combat.Fitted;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class WarpCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-warp-disruption.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(9000000)]
    [InlineData(10000000)]
    [InlineData(15000000)]
    [InlineData(16000000)]
    public void Retry_refresh_and_stop_snapshots_replay_status_timers_and_events(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(30000000);
        var hash = sim.StateHash();
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(30000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(30000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    [Fact]
    public void Warp_ticks_allocate_zero_and_meet_tick_time_gate()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(30000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var allocation = new AllocationMeasurement())
        {
            for (var tick = 1; tick <= 30; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1_000_000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "Warp disruption tick exceeded one second.");
    }

    [Fact]
    public void Paid_strength_refresh_does_not_stack_and_stop_removes_status_and_pending_timers()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<WarpApi>(EveModules.Id(EveModule.Warp));
        var fitted = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var source = session.Definition.Module(0);
        var recipient = session.Definition.Ship(1);
        sim.AdvanceTo(5000000);
        Assert.Equal(10000000, api.Read(source).RetryAtUs);
        Assert.Equal(0, fitted.WarpStatus(recipient));
        sim.AdvanceTo(10000000);
        Assert.Equal(1, fitted.WarpStatus(recipient));
        Assert.Equal(15000000, api.Read(source).ExpiresAtUs);
        sim.AdvanceTo(15000000);
        Assert.Equal(1, fitted.WarpStatus(recipient));
        Assert.Equal(2, api.Read(source).Activations);
        Assert.Equal(20000000, api.Read(source).ExpiresAtUs);
        sim.AdvanceTo(16000000);
        Assert.False(api.Read(source).Active || api.Read(source).EffectActive);
        Assert.Equal(0, fitted.WarpStatus(recipient));
        Assert.Equal(0, sim.Footprint().PendingEvents);
        sim.AdvanceTo(30000000);
        Assert.Equal(2, api.Read(source).Activations);
        Assert.Equal(2, sim.DrainEvents().Count(e => e.Code == (int)EveEvent.EffectEnded));
    }

    [Fact]
    public void Admission_rejects_uncaptured_mechanisms_and_uses_compiled_capabilities()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        var recipient = input.Ships[1];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, recipient] });
        Assert.False(Admit(source with { WarpFit = null }).Accepted);
        var fit = Eft.Parse(Shared.Data, Case.Input.Ships[0].WarpEft!, SkillProfile.AllFive).Fit!;
        Assert.False(Admit(source with { WarpFit = FitCompiler.Compile(Shared.Data, fit, [104]) }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { FitPath = "med:9" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { StopAtUs = null }] }).Accepted);
        Assert.False(Admit(source with { Position = new(1e6, 0, 0) }).Accepted);
        Assert.False(Admit(source with { Velocity = new(1, 0, 0) }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { Ships = [source, recipient with
        { WarpFit = null }] }).Accepted);
        var scram = Eft.Parse(Shared.Data, "[Rifter, scram]\n\nWarp Scrambler II\n", SkillProfile.AllFive).Fit!;
        var scramFit = FitCompiler.Compile(Shared.Data, scram, [104, 872]);
        var inRange = input with { Ships = [source, recipient with { Position = new(5000, 0, 0) }] };
        Assert.True((source.Position - inRange.Ships[1].Position).Length()
            < scramFit.Evaluate().Attribute(source.Modules[0].FitPath!, 54));
        Assert.True(CombatAdmission.Compile(inRange).Accepted);
        Assert.False(CombatAdmission.Compile(inRange with
        { Ships = [source with { WarpFit = scramFit }, inRange.Ships[1]] }).Accepted);
        var changed = Admit(source with { LockRange = 1, CapacitorCapacity = 1e8,
            Modules = [source.Modules[0] with { CycleUs = 1, Range = 1, CapacitorCost = 1e8,
                Warp = new(99) }] }).Value!;
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var overridden = new Simulation(changed.Simulation);
        baseline.AdvanceTo(30000000);
        overridden.AdvanceTo(30000000);
        Assert.Equal(baseline.StateHash(), overridden.StateHash());
        Assert.Equal(baseline.DrainEvents(), overridden.DrainEvents());
    }
}
