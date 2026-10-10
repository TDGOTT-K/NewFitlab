using NEngine.Host;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DroneCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-drone-lifecycle.json"));

    [Fact]
    public void Schema_two_explicitly_rejects_independent_drone_shots()
    {
        var scenario = Case with { SchemaVersion = 2, ObserveAtUs = [0, 8000000] };
        var admitted = CombatAdmission.Compile(scenario.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(admitted.Simulation);
        sim.AdvanceTo(8000000);
        Assert.Contains(sim.DrainEvents(), e => e.Code == (int)EveEvent.TurretResolved
            && admitted.Definition.IsDrone(e.Source));
        var error = Assert.Throws<InvalidDataException>(() => CombatCaseRunner.Run(scenario, Shared.Data));
        Assert.StartsWith("Schema 2 shot observations do not support drone endpoints:", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000000)]
    [InlineData(8000000)]
    [InlineData(22000000)]
    [InlineData(40000000)]
    public void Lifecycle_snapshots_replay_exact_state_and_events(long checkpoint)
    {
        var admitted = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data));
        Assert.True(admitted.Accepted, admitted.Location);
        var sim = new Simulation(admitted.Value!.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(40000000);
        var hash = sim.StateHash();
        Assert.Equal("7A1201C8F75EEF2543B1962306DB69D0A191B1BD9FE541AF534D4940AE58E051", hash);
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        sim.AdvanceTo(40000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(admitted.Value.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(40000000);
        Assert.Equal(hash, fork.StateHash());
    }

    [Fact]
    public void Pursuit_attack_and_recall_ticks_allocate_exactly_zero()
    {
        var admitted = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data)).Value!;
        var warm = new Simulation(admitted.Simulation);
        warm.AdvanceTo(40000000);
        var sim = new Simulation(admitted.Simulation);
        sim.AdvanceTo(0);
        var before = GC.GetAllocatedBytesForCurrentThread();
        sim.AdvanceTo(40000000);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Deployed_drone_does_not_consume_hull_population_or_ship_entity_slots()
    {
        var scenario = Case.Input;
        var carrier = scenario.Ships.Single(s => s.DroneEft is not null);
        var target = scenario.Ships.Single(s => s.Id == "zeta");
        var drone = scenario.Ships.Single(s => s.Drone is not null);
        var hulls = new[] { carrier, target }.Concat(Enumerable.Range(0, 98).Select(i =>
            target with { Id = "zeta.extra." + i.ToString("D2") })).ToArray();
        var result = CombatAdmission.Compile((scenario with { Ships = hulls.Append(drone).ToArray() })
            .Scenario(Shared.Data));
        Assert.True(result.Accepted, result.Location);
        var definition = result.Value!.Definition;
        Assert.Equal(100, definition.Ships.Length);
        Assert.Equal(1, definition.Drones.Length);
        var droneEntity = definition.Drone(0);
        Assert.False(definition.IsShip(droneEntity));
        Assert.True(definition.IsDrone(droneEntity));
    }

    [Theory]
    [InlineData(5, "Tristan", false, true)]
    [InlineData(6, "Tristan", false, false)]
    [InlineData(2, "Tristan", true, true)]
    [InlineData(3, "Tristan", true, false)]
    [InlineData(5, "Dominix", false, true)]
    [InlineData(6, "Dominix", false, false)]
    public void Admission_uses_final_fitted_bandwidth_and_counts_all_deploying_drones(
        int count, string hull, bool stabilizer, bool accepted)
    {
        var scenario = Case;
        var carrier = scenario.Input.Ships.Single(s => s.DroneEft is not null) with
        {
            DroneEft = "[" + hull + ", bandwidth]\n" + (stabilizer ? "Warp Core Stabilizer I\n" : "")
                + "Hobgoblin II x" + count + "\n",
        };
        var prototype = scenario.Input.Ships.Single(s => s.Drone is not null);
        var ships = new[] { carrier, scenario.Input.Ships.Single(s => s.Id == "zeta") }
            .Concat(Enumerable.Range(0, count).Select(i => prototype with
            {
                Id = "alpha.drone." + i,
            })).ToArray();
        var result = CombatAdmission.Compile((scenario.Input with { Ships = ships }).Scenario(Shared.Data));
        Assert.Equal(accepted, result.Accepted);
        Assert.Equal(accepted ? CombatAdmissionError.None : CombatAdmissionError.Capacity, result.Error);
    }

    [Theory]
    [InlineData("Hobgoblin II x0", 1, 5, CombatAdmissionError.Capacity)]
    [InlineData("Hobgoblin II x1", 2, 5, CombatAdmissionError.Capacity)]
    [InlineData("Hobgoblin II x1", 1, 1, CombatAdmissionError.Value)]
    [InlineData("Ogre II x1", 1, 5, CombatAdmissionError.Value)]
    [InlineData("Mining Drone I x1", 1, 5, CombatAdmissionError.Value)]
    [InlineData("Bouncer II x1", 1, 25, CombatAdmissionError.Value)]
    public void Admission_requires_fitted_group_quantity_and_actual_bandwidth(
        string group, int count, double bandwidth, CombatAdmissionError error)
    {
        var scenario = Case;
        var carrier = scenario.Input.Ships.Single(s => s.DroneEft is not null) with
        { DroneEft = "[Tristan, inventory]\n" + group + "\n" };
        var prototype = scenario.Input.Ships.Single(s => s.Drone is not null);
        var ships = new[] { carrier, scenario.Input.Ships.Single(s => s.Id == "zeta") }
            .Concat(Enumerable.Range(0, count).Select(i => prototype with
            { Id = "alpha.drone." + i, Drone = prototype.Drone! with { BandwidthMegabits = bandwidth } })).ToArray();
        var result = CombatAdmission.Compile((scenario.Input with { Ships = ships }).Scenario(Shared.Data));
        Assert.False(result.Accepted);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Admission_rejects_moving_carriers_before_launch()
    {
        var scenario = Case.Input.Scenario(Shared.Data);
        var fit = FitCompiler.Compile(Shared.Data,
            Eft.Parse(Shared.Data, "[Tristan, moving carrier]\nHobgoblin II x1\n", SkillProfile.AllFive).Fit!);
        var ships = scenario.Ships.Select(s => s.Id == "alpha"
            ? s with { Motion = new(fit, new(1, 0, 0)) } : s).ToArray();
        var result = CombatAdmission.Compile(scenario with { Ships = ships });
        Assert.False(result.Accepted);
        Assert.Equal(CombatAdmissionError.UnsupportedMotion, result.Error);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1000000, 100)]
    [InlineData(100, 0)]
    [InlineData(100, 1000000)]
    public void Caller_capability_mutations_do_not_change_compiled_drone_runtime(double dockRange, double dockSpeed)
    {
        var scenario = Case;
        var prototype = scenario.Input.Ships.Single(s => s.Drone is not null);
        var changed = prototype with
        {
            Drone = prototype.Drone! with { MaxSpeed = 0, CruiseSpeed = 0, Mass = 0, Inertia = 0,
                ChaseDistance = 0, FlyRange = 0, DockRange = dockRange, DockSpeed = dockSpeed },
            Modules = [prototype.Modules[0] with { Damage = 1 }],
        };
        var ships = scenario.Input.Ships.Select(s => s.Id == prototype.Id ? changed : s).ToArray();
        var result = CombatAdmission.Compile((scenario.Input with { Ships = ships }).Scenario(Shared.Data));
        Assert.True(result.Accepted, result.Location);
        Assert.Equal(100, result.Value!.Definition.Drones[0].Parameters.DockRange);
        Assert.Equal(100, result.Value.Definition.Drones[0].Parameters.DockSpeed);
        var sim = new Simulation(result.Value!.Simulation);
        sim.AdvanceTo(40000000);
        Assert.Equal("7A1201C8F75EEF2543B1962306DB69D0A191B1BD9FE541AF534D4940AE58E051",
            sim.StateHash());
        var baseline = new Simulation(CombatAdmission.Compile(scenario.Input.Scenario(Shared.Data)).Value!.Simulation);
        baseline.AdvanceTo(40000000);
        Assert.Equal(baseline.DrainEvents(), sim.DrainEvents());
    }
}
