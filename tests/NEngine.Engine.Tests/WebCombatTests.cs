using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Web;
using NEngine.Rules.Eve.Combat.Fitted;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class WebCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-stasis-web.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(4999999)]
    [InlineData(5000000)]
    [InlineData(10000000)]
    [InlineData(20999999)]
    [InlineData(21000000)]
    public void Checkpoints_replay_live_attributes_timers_and_events_in_same_and_fresh_simulation(long checkpoint)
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
    public void Paid_cycles_refresh_and_stop_allocate_zero_and_meet_tick_time_gate()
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
        Assert.True(maximum <= Stopwatch.Frequency, "Web tick exceeded one second.");
        var api = sim.Api<WebApi>(EveModules.Id(EveModule.Web));
        var fitted = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        Assert.False(api.Read(session.Definition.Module(0)).EffectActive);
        Assert.Equal(513.28125, fitted.MaxSpeed(session.Definition.Ship(1)));
        Assert.Equal(0, sim.Footprint().PendingEvents);
    }

    [Fact]
    public void Admission_requires_bounded_fits_and_ignores_captured_capability_overrides()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        var recipient = input.Ships[1];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, recipient] });
        Assert.False(Admit(source with { WebFit = null }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { FitPath = "med:9" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { StopAtUs = null }] }).Accepted);
        Assert.False(Admit(source with { Position = new(1e6, 0, 0) }).Accepted);
        Assert.False(Admit(source with { Motion = new(source.WebFit!, Vec3.Zero) }).Accepted);
        Assert.False(Admit(source with
            { Modules = [source.Modules[0] with { Kind = ModuleKind.SensorDamp }] }).Accepted);
        var changed = Admit(source with { LockRange = 1, CapacitorCapacity = 1e8,
            Modules = [source.Modules[0] with { CycleUs = 1, Range = 1, CapacitorCost = 1e8, WebPercent = -99 }] });
        Assert.True(changed.Accepted);
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var overridden = new Simulation(changed.Value!.Simulation);
        baseline.AdvanceTo(60000000);
        overridden.AdvanceTo(60000000);
        Assert.Equal(baseline.StateHash(), overridden.StateHash());
        Assert.Equal(baseline.DrainEvents(), overridden.DrainEvents());
    }
}
