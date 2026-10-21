using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;
using C = NEngine.Rules.Eve.Combat;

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
    public void Same_batch_owner_and_orbit_member_deaths_never_publish_abandonment()
    {
        var input = Case("journey").Input.Scenario(Shared.Data) with { DroneCommands = [] };
        var d = CombatAdmission.Compile(input).Value!.Definition;
        IModuleFactory[] modules = [new C.Capacitor.CapacitorFactory(d), new C.Defense.DefenseFactory(d),
            new SpaceFactory(d), new C.Targeting.TargetingFactory(d), new C.Turrets.TurretFactory(d),
            new C.Repairs.RepairFactory(d), new C.Fitted.FittedFactory(d), new C.Missiles.MissileFactory(d),
            new DroneFactory(d), new LethalBatch(d)];
        EventSeed Order(long time, DroneOrder order) => new(time, EvePhases.Id(EvePhase.OrdinaryActivation),
            time, EveModules.Id(EveModule.Drones), (int)order, d.Drone(0), -1, 0);
        var admitted = SimulationAdmission.Compile(new(d.EntityCount, d.EntityCount, EvePhases.Count, 64, 4096,
            modules, [Order(1000000, DroneOrder.Launch), Order(2000000, DroneOrder.ReturnAndOrbit)],
            EvePhases.Policies())).Value!;
        var sim = new Simulation(admitted); sim.AdvanceTo(2000000); var saved = sim.Capture();
        sim.AdvanceTo(2050000); var events = sim.DrainEvents(); var hash = sim.StateHash();
        Assert.Equal(2, events.Count(e => e.TimeUs == 2050000 && e.Code == (int)EveEvent.ShipDestroyed));
        Assert.DoesNotContain(events, e => e.Code == (int)EveEvent.DroneStateChanged
            && e.Target == d.Drone(0) && e.Value == (int)DroneStatus.Abandoned);
        Assert.Equal(DroneStatus.Destroyed, sim.Api<DroneApi>(EveModules.Id(EveModule.Drones)).Read(d.Drone(0)).Status);
        sim.Restore(saved); sim.AdvanceTo(2050000);
        Assert.Equal(hash, sim.StateHash()); Assert.Equal(events, sim.DrainEvents());
    }

    private sealed class LethalBatch(CombatDefinition d) : IModuleFactory, ISimulationModule
    {
        private C.Defense.DefenseCommands damage = null!;
        public ModuleId Id => new(9);
        public ISimulationModule Create() => new LethalBatch(d);
        public void Initialize(ModuleContext c) => c.Schedule(new(2050000,
            EvePhases.Id(EvePhase.OrdinaryActivation), 0, c.Id, 0, EntityId.None, 0, 0));
        public void Bind(ModuleContext c) => damage = C.Defense.DefenseCommands.Bind(c);
        public void Handle(in ScheduledEvent item, ModuleContext c)
        {
            damage.Damage(d.Ship(1), d.Ship(0), EntityId.None, 0, 1e9, new(1, 0, 0, 0));
            damage.Damage(d.Ship(1), d.Drone(0), EntityId.None, 0, 1e9, new(1, 0, 0, 0));
        }
        public void Apply(in DeferredCommand command, ModuleContext c) { }
        public void Settle(ModuleContext c) { }
    }

    [Theory, InlineData("owner-loss", 23600000, 60000000), InlineData("journey", 0, 120000000)]
    public void Native_lifecycle_motion_allocates_nothing_and_owner_loss_clears_orbit(string suffix, long start,
        long end)
    {
        var session = CombatAdmission.Compile(Case(suffix).Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(end);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(start);
        var entity = session.Definition.Drone(0);
        var drones = sim.Api<DroneApi>(EveModules.Id(EveModule.Drones));
        using (var allocation = new AllocationMeasurement())
        {
            sim.AdvanceTo(end);
            Assert.Equal(0, allocation.AllocatedBytes);
        }
        if (suffix != "owner-loss") return;
        var row = drones.Read(entity);
        Assert.Equal(DroneStatus.Abandoned, row.Status);
        Assert.Equal(0, row.Task); Assert.Equal(-1, row.Target); Assert.Equal(-1, row.LockTarget);
        Assert.Equal(0, row.LockDueUs); Assert.False(row.Active);
        Assert.Equal(Vec3.Zero, row.DesiredVelocity); Assert.True(drones.InSpace(entity));
        Assert.Contains(sim.DrainEvents(), e => e.TimeUs == 23625000 && e.Code == (int)EveEvent.ShipDestroyed);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Public_owner_loss_retains_abandoned_identity_and_verifies_without_claiming_native_shot_parity(
        bool scripted)
    {
        // Public high:0 has a different random identity than native eft-4. Native exact values are tested offline.
        var input = RuntimeDroneTests.PublicInput(Case("owner-loss"));
        input = input with { Setup = input.Setup + "setup.setModuleState('zeta','high:0','active');"
            + "setup.setModuleTarget('zeta','high:0','alpha');" };
        if (scripted) input = RuntimeDroneTests.ScriptInput(input);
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
            Assert.Contains(last.Entities, e => e.Id == member.Id && e.State == "abandoned");
            Assert.Single(frames.SelectMany(f => f.Events), e => e.Kind == "spawned");
            Assert.DoesNotContain(frames.SelectMany(f => f.Events), e => e.Kind == "despawned");
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
