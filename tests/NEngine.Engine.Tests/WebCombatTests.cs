using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Web;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class WebCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-stasis-web.json"));

    [Theory, InlineData(500000), InlineData(5500000)]
    public void Live_web_start_and_stop_preserve_continuous_motion(long boundary)
    {
        var input = Case.Input.Scenario(Shared.Data);
        input = input with { Ships = input.Ships.Select(s => s with { SessionFit = s.WebFit,
            Motion = new(s.WebFit!, new(1, 0, 0)), Velocity = new(100, 0, 0),
            Capacitor = s.CapacitorCapacity, Modules = s.Modules.Select(m => m with { Active = false,
                WebPercent = s.WebFit!.Evaluate().Items[m.FitPath!][20] }).ToArray() }).ToArray() };
        var result = CombatAdmission.Compile(input, replayProjection: true);
        Assert.True(result.Accepted, result.Error + ":" + result.Location);
        var admitted = result.Value!;
        var sim = new Simulation(admitted.Simulation); var target = admitted.Definition.Ship(1);
        var fitted = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var speed = fitted.MaxSpeed(target); var tau = fitted.Inertia(target) * fitted.Mass(target) / 1e6;
        SpaceRow At(double t) => t <= 0.5 ? MotionTests.Oracle(new(new(5000, 0, 0), new(100, 0, 0)),
            new(speed, 0, 0), tau, t) : t <= 5.5 ? MotionTests.Oracle(At(0.5), new(speed * 0.4, 0, 0), tau, t - 0.5)
                : MotionTests.Oracle(At(5.5), new(speed, 0, 0), tau, t - 5.5);
        var web = admitted.Definition.Module(0); var owner = EveModules.Id(EveModule.Web);
        Assert.True(sim.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 0,
            [new(500000, new(0), 0, owner, 4, web, 0, 0), new(750000, new(0), 0, owner, 3, web, 0, 0)]).Value!));
        var space = sim.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        sim.AdvanceTo(boundary - 1); var before = space.Read(target); var saved = sim.Capture();
        sim.AdvanceTo(boundary); var after = space.Read(target);
        MotionTests.Check(At(boundary / 1e6), after);
        Assert.InRange((after.Position - before.Position).Length(), 0, 0.001);
        Assert.InRange((after.Velocity - before.Velocity).Length(), 0, 0.001);
        Assert.Equal(boundary == 500000, sim.Api<WebApi>(owner).Read(web).EffectActive);
        var expected = sim.StateHash(); sim.Restore(saved); sim.AdvanceTo(boundary);
        Assert.Equal(after, space.Read(target)); Assert.Equal(expected, sim.StateHash());
        sim.AdvanceTo(boundary + 100000); MotionTests.Check(At((boundary + 100000) / 1e6), space.Read(target));
    }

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
