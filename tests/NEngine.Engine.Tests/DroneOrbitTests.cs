using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class DroneOrbitTests
{
    private static CombatCase Case(string suffix) => CombatCase.Read(Path.Combine(ScenarioStdioClient.Root,
        "cases/combat/combat-drone-orbit-" + suffix + ".json"));

    [Fact]
    public void Orbit_wire_and_case_family_are_distinct_without_reinterpreting_existing_values()
    {
        Assert.Equal(4, (int)DroneOrder.Launch); Assert.Equal(5, (int)DroneOrder.Engage);
        Assert.Equal(6, (int)DroneOrder.ReturnToBay); Assert.Equal(8, (int)DroneOrder.ReturnAndOrbit);
        Assert.Equal(4, (int)DroneStatus.Abandoned);
        Assert.False(RuntimeDroneCombatCase.Valid(Case("journey") with { CaptureFamily = "another-family" }));
        Assert.False(RuntimeDroneCombatCase.Valid(Case("journey") with { SchemaVersion = 19, CaptureFamily = null }));
    }

    [Fact]
    public void Native_owner_loss_clears_orbit_task_and_abandoned_motion_allocates_nothing()
    {
        var session = CombatAdmission.Compile(Case("owner-loss").Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(60000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(23600000);
        var entity = session.Definition.Drone(0);
        var drones = sim.Api<DroneApi>(EveModules.Id(EveModule.Drones));
        Assert.Equal(3, drones.Read(entity).Task);
        using (var allocation = new AllocationMeasurement())
        {
            sim.AdvanceTo(60000000);
            Assert.Equal(0, allocation.AllocatedBytes);
        }
        var row = drones.Read(entity);
        Assert.Equal(DroneStatus.Abandoned, row.Status);
        Assert.Equal(0, row.Task); Assert.Equal(-1, row.Target); Assert.Equal(-1, row.LockTarget);
        Assert.Equal(0, row.LockDueUs); Assert.False(row.Active);
        Assert.Equal(Vec3.Zero, row.DesiredVelocity); Assert.True(drones.InSpace(entity));
        Assert.Contains(sim.DrainEvents(), e => e.TimeUs == 23625000 && e.Code == (int)EveEvent.ShipDestroyed);
    }

    [Fact]
    public void Return_journey_sustained_orbit_and_reengagement_allocate_nothing()
    {
        var session = CombatAdmission.Compile(Case("journey").Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(120000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        using var allocation = new AllocationMeasurement();
        sim.AdvanceTo(120000000);
        Assert.Equal(0, allocation.AllocatedBytes);
    }

    [Fact]
    public async Task Public_owner_loss_retains_abandoned_identity_and_verifies_without_claiming_native_shot_parity()
    {
        // Public high:0 has a different random identity than native eft-4. Native exact values are tested offline.
        var input = RuntimeDroneTests.PublicInput(Case("owner-loss"));
        input = input with { Setup = input.Setup + "setup.setModuleState('zeta','high:0','active');"
            + "setup.setModuleTarget('zeta','high:0','alpha');" };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            for (var tick = 1; tick <= input.DurationSeconds; tick++) session.Step("t" + tick, session.Revision);
            var frames = session.Frames(1, session.Tick).Frames;
            var last = frames.Last();
            Assert.Equal("destroyed", last.Entities.Single(e => e.Id == "alpha").State);
            var group = Assert.Single(last.Entities.Single(e => e.Id == "alpha").DroneGroups!);
            Assert.Equal("abandoned", group.Status); Assert.Null(group.Order);
            Assert.Equal(0, group.OccupiedActive); Assert.Equal(0, group.OccupiedBandwidth);
            var member = Assert.Single(group.Members);
            Assert.Equal("abandoned", member.Status); Assert.Null(member.TargetId);
            Assert.Contains(last.Entities, e => e.Id == member.Id && e.State == "alive");
            Assert.Single(frames.SelectMany(f => f.Events), e => e.Kind == "spawned");
            Assert.DoesNotContain(frames.SelectMany(f => f.Events), e => e.Kind == "despawned");
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
