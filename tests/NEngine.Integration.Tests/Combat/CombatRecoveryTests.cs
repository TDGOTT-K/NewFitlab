using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

[Collection("Combat")]
public sealed class CombatRecoveryTests
{
    [Fact]
    public void Lethal_batch_has_the_same_failure_after_each_restore()
    {
        var admitted = CombatAdmission.Compile(CombatTestScenarios.Duel(1));
        Assert.True(admitted.Accepted);
        var simulation = new Simulation(admitted.Value!.Simulation);
        var saved = simulation.Capture();
        var before = simulation.StateHash();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var error = Assert.Throws<EveCapabilityGapException>(() => simulation.AdvanceTo(0));
            Assert.Equal("ship-destruction", error.Mechanism);
            simulation.Restore(saved);
            Assert.Equal(before, simulation.StateHash());
        }
    }

    [Theory]
    [InlineData("rifter-duel-close")]
    [InlineData("rifter-duel-falloff")]
    [InlineData("rifter-long-range-low-capacitor")]
    [InlineData("rifter-empty-magazine")]
    public void Pending_combat_work_replays_after_restore_and_fork(string fixture)
    {
        var record = CombatRecord.Read(fixture);
        var admitted = CombatAdmission.Compile(record.Scenario()).Value!;
        var simulation = new Simulation(admitted.Simulation);
        simulation.AdvanceTo(2_000_000);
        simulation.DrainEvents();
        var saved = simulation.Capture();
        var before = simulation.StateHash();
        var end = record.Boundaries[^1].TimeUs;
        simulation.AdvanceTo(end);
        var hash = simulation.StateHash();
        var events = simulation.DrainEvents();
        Assert.NotEmpty(events);
        simulation.Restore(saved);
        Assert.Equal(before, simulation.StateHash());
        simulation.AdvanceTo(end);
        Assert.Equal(hash, simulation.StateHash());
        Assert.Equal(events, simulation.DrainEvents());
        var fork = new Simulation(admitted.Simulation);
        fork.Restore(saved);
        fork.AdvanceTo(end);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }
}
