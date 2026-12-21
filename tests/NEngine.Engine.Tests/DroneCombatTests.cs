using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Admission;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DroneCombatTests
{
    private static CombatCase Case => CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-drone-lifecycle.json"));

    [Theory]
    [InlineData(0)]
    [InlineData(1000000)]
    [InlineData(8000000)]
    [InlineData(22000000)]
    public void Lifecycle_snapshots_replay_exact_state_and_events(long checkpoint)
    {
        var admitted = CombatAdmission.Compile(Case.Input.Scenario(Shared.Data));
        Assert.True(admitted.Accepted, admitted.Location);
        var sim = new Simulation(admitted.Value!.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(40000000);
        var hash = sim.StateHash();
        Assert.Equal("PIN_HASH", hash);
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

    [Theory]
    [InlineData(5, false, true)]
    [InlineData(6, false, false)]
    [InlineData(2, true, true)]
    [InlineData(3, true, false)]
    public void Admission_uses_final_fitted_bandwidth_and_counts_all_deploying_drones(
        int count, bool stabilizer, bool accepted)
    {
        var scenario = Case;
        var carrier = scenario.Input.Ships.Single(s => s.DroneEft is not null) with
        {
            DroneEft = "[Tristan, bandwidth]\n" + (stabilizer ? "Warp Core Stabilizer I\n" : "")
                + "Hobgoblin II x" + count + "\n",
        };
        var prototype = scenario.Input.Ships.Single(s => s.Drone is not null);
        var ships = new[] { carrier, scenario.Input.Ships.Single(s => s.Id == "zeta") }
            .Concat(Enumerable.Range(0, count).Select(i => prototype with { Id = "alpha.drone." + i })).ToArray();
        var result = CombatAdmission.Compile((scenario.Input with { Ships = ships }).Scenario(Shared.Data));
        Assert.Equal(accepted, result.Accepted);
        Assert.Equal(accepted ? CombatAdmissionError.None : CombatAdmissionError.Capacity, result.Error);
    }
}
