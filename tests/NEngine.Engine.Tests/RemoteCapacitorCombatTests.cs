using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.RemoteCapacitor;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class RemoteCapacitorCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-remote-capacitor.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(4999999)]
    [InlineData(5000000)]
    [InlineData(10000000)]
    [InlineData(60000000)]
    public void Checkpoints_replay_payments_deliveries_and_retries_in_same_and_fresh_simulation(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(60000000);
        var hash = sim.StateHash();
        Assert.Equal("74B2D695E295BEC1686E97619F61D959811612B1A3BE94D16BE322138C60342E", hash);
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
    public void Transmission_retries_and_capacity_clipping_allocate_zero_and_meet_tick_time_gate()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(60000000);
        var sim = new Simulation(session.Simulation);
        _ = Stopwatch.GetTimestamp();
        long allocated;
        long maximum = 0;
        using (var allocation = new AllocationMeasurement())
        {
            for (var tick = 0; tick <= 60; tick++)
            {
                var start = Stopwatch.GetTimestamp();
                sim.AdvanceTo(tick * 1_000_000L);
                maximum = Math.Max(maximum, Stopwatch.GetTimestamp() - start);
            }
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.True(maximum <= Stopwatch.Frequency, "Remote capacitor tick exceeded one second.");
    }

    [Fact]
    public void Initial_missing_payment_retries_then_full_recipient_still_pays()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var ships = input.Ships.ToArray();
        ships[0] = ships[0] with { Capacitor = 10 };
        ships[3] = ships[3] with { Capacitor = ships[3].CapacitorCapacity };
        var session = CombatAdmission.Compile(input with { Ships = ships }).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<RemoteCapacitorApi>(EveModules.Id(EveModule.RemoteCapacitor));
        var cap = sim.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        sim.AdvanceTo(0);
        var module = session.Definition.Module(0);
        var row = api.Read(module);
        Assert.Equal(0, row.Activations);
        Assert.Equal(5000000, row.RetryAtUs);
        Assert.Equal(10, cap.Amount(session.Definition.Ship(0), 0));
        Assert.Contains(sim.DrainEvents(), e => e.Reason == (int)EveReason.InsufficientCapacitor);
        sim.AdvanceTo(5000000);
        row = api.Read(module);
        Assert.Equal(1, row.Activations);
        Assert.Equal(0, row.Applied);
        Assert.Equal(39, row.Requested);
        Assert.Equal(10000000, row.ReadyAtUs);
        Assert.Equal(-1, row.RetryAtUs);
        Assert.True(row.Active);
        var beforePayment = Recharge.At(312.5, 93.75, 10, 0, 5000000);
        Assert.Equal(beforePayment - 30.75, row.SourceAmount);
        Assert.Contains(sim.DrainEvents(), e => e.Reason == (int)EveReason.RecipientFull);
    }

    [Fact]
    public void Multiple_sources_settle_delivery_before_next_source_tests_headroom()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var ships = input.Ships.ToArray();
        ships[1] = ships[1] with { LockedTargets = ["zeta"] };
        ships[3] = ships[3] with { Capacitor = ships[3].CapacitorCapacity - 60 };
        var session = CombatAdmission.Compile(input with { Ships = ships }).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<RemoteCapacitorApi>(EveModules.Id(EveModule.RemoteCapacitor));
        sim.AdvanceTo(0);
        var first = api.Read(session.Definition.Module(0));
        var second = api.Read(session.Definition.Module(1));
        Assert.Equal(39, first.Applied);
        Assert.Equal(21, second.Applied);
        Assert.Equal(first.TargetAfter, second.TargetBefore);
        Assert.Equal(312.5, second.TargetAfter);
        Assert.Equal(156.25 - 30.75, first.SourceAmount);
        Assert.Equal(312.5 - 30.75, second.SourceAmount);
        Assert.False(api.Read(session.Definition.Module(2)).Active);
        Assert.Contains(sim.DrainEvents(), e => e.Reason == (int)EveReason.OutOfRange);
    }

    [Fact]
    public void Admission_requires_friendly_fitted_slice_and_replaces_numerical_overrides()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        CombatAdmissionResult Admit(CombatShipInput changed)
        {
            var ships = input.Ships.ToArray();
            ships[0] = changed;
            return CombatAdmission.Compile(input with { Ships = ships });
        }
        Assert.False(Admit(source with { RemoteCapacitorFit = null }).Accepted);
        Assert.False(Admit(source with { Team = "enemy" }).Accepted);
        Assert.False(Admit(source with { Velocity = new(1, 0, 0) }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { FitPath = "high:9" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Target = "alpha" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Ammo = 1 }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { StopAtUs = 5000000 }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Kind = ModuleKind.Nos }] }).Accepted);
        var changed = Admit(source with { CapacitorCapacity = 1e8, CapacitorRechargeSeconds = 1, LockRange = 1,
            Modules = [source.Modules[0] with { CycleUs = 1, CapacitorCost = 999, Range = 1,
                RemoteCapacitor = new(0, 0, 0, 0) }] });
        Assert.True(changed.Accepted);
        var baseline = new Simulation(CombatAdmission.Compile(input).Value!.Simulation);
        var overridden = new Simulation(changed.Value!.Simulation);
        baseline.AdvanceTo(60000000);
        overridden.AdvanceTo(60000000);
        Assert.Equal(baseline.StateHash(), overridden.StateHash());
        Assert.Equal(baseline.DrainEvents(), overridden.DrainEvents());
    }
}
