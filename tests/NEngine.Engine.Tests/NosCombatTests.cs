using System.Diagnostics;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Nos;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class NosCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-nos.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(3000000)]
    [InlineData(5000000)]
    [InlineData(10000000)]
    [InlineData(60000000)]
    public void Transfers_and_condition_rejection_replay_fixed_state_and_events(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(120000000);
        var hash = sim.StateHash();
        Assert.Equal("EDEC0110EC2BB556E9066D7F92A3E426A97DC06841860FFE6379EC03F86F98AC", hash);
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
    public void Nos_ticks_allocate_zero_and_meet_tick_time_gate()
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
        Assert.True(maximum <= Stopwatch.Frequency, "NOS tick exceeded one second.");
    }

    [Fact]
    public void Transfer_is_conservative_and_amount_condition_keeps_paid_cycle_active()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<NosApi>(EveModules.Id(EveModule.Nos));
        var cap = sim.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        sim.AdvanceTo(0);
        var row = api.Read(session.Definition.Module(0));
        Assert.True(row.ConditionSatisfied);
        Assert.Equal(row.SourceAfter - row.SourceBefore, row.TargetBefore - row.TargetAfter, 12);
        Assert.Equal(68.75 + 187.5, row.SourceAfter + row.TargetAfter, 12);
        Assert.InRange(row.RangeMultiplier, 0.8408964152537144, 0.8408964152537146);
        Assert.False(api.Read(session.Definition.Module(1)).Active);
        sim.AdvanceTo(1000000);
        Assert.True(cap.Amount(session.Definition.Ship(0), 1000000) > row.SourceAfter);
        Assert.True(cap.Amount(session.Definition.Ship(1), 1000000) > row.TargetAfter);
        sim.AdvanceTo(10000000);
        row = api.Read(session.Definition.Module(0));
        Assert.False(row.ConditionSatisfied);
        Assert.Equal(0, row.Applied);
        Assert.True(row.Active);
        Assert.Equal(3, row.Activations);
        Assert.Equal(15000000, row.ReadyAtUs);
        Assert.True(row.SourceBefore > row.TargetBefore);
        Assert.True(row.SourceBefore / session.Definition.Ships[0].Capacitor.Capacity
            < row.TargetBefore / session.Definition.Ships[1].Capacitor.Capacity);
        Assert.Contains(sim.DrainEvents(), e => e.Reason == (int)EveReason.NosAmountCondition);
    }

    [Fact]
    public void Numerical_overrides_cannot_replace_compiled_capabilities()
    {
        var original = Case.Input.Scenario(Shared.Data);
        var ships = original.Ships.Select(s => s with
        {
            CapacitorCapacity = 1e8, CapacitorRechargeSeconds = 1,
            Modules = s.Modules.Select(m => m with
            {
                CycleUs = 1, Range = 1e8, CapacitorCost = 1e8, Nos = new(1e8, 0),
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
    public void Admission_requires_fitted_distinct_ordinary_nos_and_captured_slice()
    {
        var input = Case.Input.Scenario(Shared.Data);
        var source = input.Ships[0];
        CombatAdmissionResult Admit(CombatShipInput changed) =>
            CombatAdmission.Compile(input with { Ships = [changed, input.Ships[1]] });
        Assert.False(Admit(source with { NosFit = null }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { FitPath = "high:9" }] }).Accepted);
        Assert.False(Admit(source with
        { Modules = [source.Modules[0], source.Modules[1] with { FitPath = "high:0" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Target = "alpha" }] }).Accepted);
        Assert.False(Admit(source with { Modules = [source.Modules[0] with { Kind = ModuleKind.Turret }] }).Accepted);
        var overrideShip = Case.Input.Ships[0] with
        { NosEft = "[Cruor, Override]\nSmall Energy Nosferatu II\n" };
        Assert.False(Admit(overrideShip.Input(Shared.Data)).Accepted);
        Assert.False(CombatAdmission.Compile(input with { Ships = input.Ships.Append(source).ToArray() }).Accepted);
    }
}
