using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using Xunit;

namespace NEngine.Engine.Tests;
[Collection<MotionAllocationCollection>]
public sealed class DestructionCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-destruction-retarget.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(2700000)]
    [InlineData(4050000)]
    [InlineData(8000000)]
    public void Destruction_and_explicit_switch_replay_fixed_state_and_events(long checkpoint)
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario()).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(20000000);
        var hash = sim.StateHash();
        Assert.Equal("576C236698D11C63D17A937A13894DE3B00C76C9C8DC9C752D8F19B4BF490815", hash);
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(20000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(20000000);
        Assert.Equal(hash, fork.StateHash());
    }

    [Fact]
    public void Destroyed_hull_cancels_its_cycles_and_locks_then_survivors_stop_without_switch_inputs()
    {
        var input = Case.Input.Scenario() with { Commands = [] };
        var session = CombatAdmission.Compile(input).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(2700000);
        var dead = session.Definition.Ship(1);
        var targeting = sim.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        for (var i = 0; i < 3; i++)
        {
            Assert.False(targeting.Contains(dead, session.Definition.Ship(i)));
            Assert.False(targeting.Contains(session.Definition.Ship(i), dead));
        }
        var row = sim.Api<TurretApi>(EveModules.Id(EveModule.Turrets)).Read(session.Definition.Module(3));
        Assert.False(row.Active);
        Assert.Equal(-1, row.Target);
        Assert.Equal(6, sim.Footprint().PendingEvents);
        sim.AdvanceTo(4050000);
        Assert.Equal(0, sim.Footprint().PendingEvents);
        sim.AdvanceTo(20000000);
        Assert.DoesNotContain(sim.DrainEvents(), e => e.TimeUs > 2700000 && e.Source == dead);
    }

    [Fact]
    public void Destruction_cleanup_and_target_switch_allocate_zero()
    {
        var session = CombatAdmission.Compile(Case.Input.Scenario()).Value!;
        new Simulation(session.Simulation).AdvanceTo(20000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        using var allocation = new AllocationMeasurement();
        sim.AdvanceTo(20000000);
        Assert.Equal(0, allocation.AllocatedBytes);
    }

    [Fact]
    public void Switch_inputs_require_real_turret_target_and_decision_boundary()
    {
        var input = Case.Input.Scenario();
        Assert.False(CombatAdmission.Compile(input with { Commands = [new(1, "alpha", "eft-4", "zeta")] }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { Commands = [new(0, "alpha", "missing", "zeta")] }).Accepted);
        Assert.False(CombatAdmission.Compile(input with { Commands = [new(0, "alpha", "eft-4", "missing")] }).Accepted);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Completed_lock_mask_preserves_hull_membership_without_allocation(bool scalable)
    {
        var fixture = CombatCase.Read(Path.Combine(ScenarioStdioClient.Root,
            "cases/combat/combat-drone-runtime-orders.json")).Input.Scenario(Shared.Data);
        var hulls = fixture.Ships.Where(s => s.Drone is null).ToArray();
        var drone = fixture.Ships.First(s => s.Drone is not null).Id;
        var targets = new[] { hulls[2].Id, drone, hulls[1].Id, hulls[2].Id, drone };
        var input = fixture with { DroneCommands = [], Ships = fixture.Ships.Select(s => s.Id == hulls[0].Id
            ? s with { LockedTargets = targets.Take(scalable ? 5 : 4).ToArray() } : s)
            .Append(hulls[1] with { Id = "fourth", LockedTargets = [], Modules = [] }).ToArray() };
        var result = CombatAdmission.Compile(input);
        Assert.True(result.Accepted, result.Location);
        var definition = result.Value!.Definition;
        var sim = new Simulation(result.Value.Simulation);
        var api = sim.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        var mask = new bool[definition.Ships.Length];
        api.ReadLockedShips(definition.Ship(0), mask);
        Assert.Equal(new[] { "eta", "zeta" }, Enumerable.Range(0, mask.Length).Where(i => mask[i])
            .Select(i => definition.Ships[i].Id));
        var snapshot = sim.Capture(); sim.Restore(snapshot);
        for (var s = 0; s < mask.Length; s++)
        {
            Array.Fill(mask, true);
            using (var allocation = new AllocationMeasurement())
            { api.ReadLockedShips(definition.Ship(s), mask); Assert.Equal(0, allocation.AllocatedBytes); }
            Assert.Equal(Enumerable.Range(0, mask.Length).Select(t =>
                api.Contains(definition.Ship(s), definition.Ship(t))), mask);
        }
    }
}
