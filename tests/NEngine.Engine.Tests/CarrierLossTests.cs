using System.Text.Json;
using NEngine.Check;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Missiles;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class CarrierLossTests
{
    private static string Root => ScenarioStdioClient.Root;
    private static CombatCase Case(string suffix) => CombatCase.Read(Path.Combine(Root,
        "cases/combat/combat-drone-carrier-" + suffix + ".json"));

    [Theory]
    [InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public void Member_damage_is_terminal_even_when_owner_dies_in_the_same_batch(bool killOwner, bool orbit)
    {
        var d = CombatAdmission.Compile(Case("deployed").Input.Scenario(Shared.Data)).Value!.Definition;
        var member = d.Drone(0);
        var admitted = SimulationAdmission.Compile(new(d.EntityCount, d.EntityCount, EvePhases.Count, 64, 4096,
            [new CapacitorFactory(d), new DefenseFactory(d), new SpaceFactory(d), new TargetingFactory(d),
                new TurretFactory(d), new RepairFactory(d), new FittedFactory(d), new MissileFactory(d),
                new DroneFactory(d), new HitProbe(d, killOwner)],
            [new(1000000, EvePhases.Id(EvePhase.OrdinaryActivation), 1, EveModules.Id(EveModule.Drones),
                (int)DroneOrder.Launch, member, -1, 0),
             new(2000000, EvePhases.Id(EvePhase.OrdinaryActivation), 2, EveModules.Id(EveModule.Drones),
                (int)(orbit ? DroneOrder.ReturnAndOrbit : DroneOrder.Engage), member, 1, 0),
             new(9000000, EvePhases.Id(EvePhase.OrdinaryActivation), 3, EveModules.Id(EveModule.Drones),
                (int)DroneOrder.Launch, member, -1, 0)], EvePhases.Policies())).Value!;
        var sim = new Simulation(admitted); sim.AdvanceTo(10000000);
        Assert.Equal(DroneStatus.Destroyed, sim.Api<DroneApi>(EveModules.Id(EveModule.Drones)).Read(member).Status);
        Assert.Equal(0, sim.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).Hitpoints(member, 10000000).Hull);
        var events = sim.DrainEvents();
        Assert.DoesNotContain(events, e => e.Target == member && e.Code == (int)EveEvent.DroneStateChanged
            && e.Value == (int)DroneStatus.Abandoned);
        Assert.Contains(events, e => e.TimeUs == 9000000 && e.Code == (int)EveEvent.CommandRejected
            && e.Reason == (int)EveReason.DroneDestroyed);
    }

    private sealed class HitProbe(CombatDefinition d, bool killOwner) : IModuleFactory, ISimulationModule
    {
        private DefenseCommands damage = null!;
        public ModuleId Id => new(9);
        public ISimulationModule Create() => new HitProbe(d, killOwner);
        public void Initialize(ModuleContext c) => c.Schedule(new(8000000,
            EvePhases.Id(EvePhase.OrdinaryActivation), 0, c.Id, 0, EntityId.None, 0, 0));
        public void Bind(ModuleContext c) => damage = DefenseCommands.Bind(c);
        public void Handle(in ScheduledEvent e, ModuleContext c)
        {
            damage.Damage(d.Ship(2), d.Drone(0), EntityId.None, 0, 1000000, new(1, 0, 0, 0));
            if (killOwner) damage.Damage(d.Ship(2), d.Ship(0), EntityId.None, 0, 1000000, new(1, 0, 0, 0));
        }
        public void Apply(in DeferredCommand c, ModuleContext context) { }
        public void Settle(ModuleContext c) { }
    }

    [Theory]
    [InlineData("deployed"), InlineData("returning"), InlineData("acquiring")]
    public void Carrier_cleanup_restores_bitwise_and_warmed_execution_allocates_nothing(string suffix)
    {
        var admitted = CombatAdmission.Compile(Case(suffix).Input.Scenario(Shared.Data)).Value!;
        foreach (var checkpoint in new[] { 7999999L, 8000000L, 9000000L })
        {
            var sim = new Simulation(admitted.Simulation);
            sim.AdvanceTo(checkpoint);
            var snapshot = sim.Capture();
            // Warm this world's existing kernel command-buffer high-water mark, then measure restored execution.
            sim.AdvanceTo(20000000); sim.Restore(snapshot);
            using (var allocation = new AllocationMeasurement())
            { sim.AdvanceTo(20000000); Assert.Equal(0, allocation.AllocatedBytes); }
            var hash = sim.StateHash(); var events = sim.DrainEvents();
            sim.Restore(snapshot); sim.AdvanceTo(20000000);
            Assert.Equal(hash, sim.StateHash()); Assert.Equal(events, sim.DrainEvents());
            var api = sim.Api<DroneApi>(EveModules.Id(EveModule.Drones));
            var survivor = admitted.Definition.Drone(0); var bay = admitted.Definition.Drone(1);
            Assert.Equal(DroneStatus.Abandoned, api.Read(survivor).Status);
            Assert.Equal(DroneStatus.Destroyed, api.Read(bay).Status);
            foreach (var entity in new[] { survivor, bay })
            {
                var row = api.Read(entity);
                Assert.Equal(0, row.Task); Assert.Equal(-1, row.Target); Assert.False(row.Active);
                Assert.Equal(-1, row.LockTarget); Assert.Equal(0, row.LockDueUs);
                Assert.Equal(Vec3.Zero, row.DesiredVelocity); Assert.False(api.OccupiesResources(entity));
            }
            var hp = sim.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
            Assert.Equal(new LayerHitpoints(0, 0, 0), hp.Hitpoints(bay, 20000000));
            Assert.Equal(hp.Hitpoints(bay, 20000000), hp.Hitpoints(bay, 40000000));
        }
    }

    [Theory]
    [InlineData("deployed"), InlineData("returning"), InlineData("acquiring")]
    public async Task Actual_carrier_kill_preserves_surviving_member_in_public_frames_and_replay(string suffix)
    {
        var c = Case(suffix);
        using var sources = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "tools/capture/combat/carrier_loss_scenarios.json")));
        var source = sources.RootElement.EnumerateArray().Single(s => s.GetProperty("id").GetString() == c.Id);
        using var evidence = CombatProvenance.ReadEvidence(Root, c.Id);
        var input = ReplayCorpus.Convert(Shared.Data, c, source, evidence.RootElement);
        // Script consequence coverage only; the complete original public setup/command schedule stays intact.
        input = input with { Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            { ["alpha"] = new Dictionary<string, string> { ["main.js"] =
                "module.exports.loop=()=>{Memory.groups=Game.ships.alpha?.droneGroups??null;};" } } };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            var initial = session.InitialFrame.Entities.Single(e => e.Id == "alpha").DroneGroups!;
            Assert.All(initial.SelectMany(g => g.Members), m => Assert.Equal("inBay", m.Status));
            var survivor = initial.Single(g => g.Path == "drone:0").Members.Single().Id;
            while (session.Tick < input.DurationSeconds) session.Step("tick" + session.Tick, session.Revision);
            var frame = session.Frames(8, 8).Frames.Single();
            Assert.Equal("destroyed", frame.Entities.Single(e => e.Id == "alpha").State);
            Assert.Contains(frame.Entities, e => e.Id == survivor && e.State == "abandoned"
                && e.Hp!.All(hp => hp > 0));
            Assert.Contains(frame.Events, e => e.Kind == "droneState" && e.TargetId == survivor
                && Equals(e.Details["reason"], "CARRIER_DESTROYED"));
            var groups = frame.Entities.Single(e => e.Id == "alpha").DroneGroups!;
            Assert.Equal("destroyed", groups.Single(g => g.Path == "drone:1").Members.Single().Status);
            Assert.All(groups, g => { Assert.Equal(0, g.OccupiedActive); Assert.Equal(0, g.OccupiedBandwidth); });
            Assert.DoesNotContain(session.Frames(1, session.Tick).Frames.SelectMany(f => f.Events),
                e => e.Kind == "despawned" && Equals(e.Details["entityId"], survivor));
            using var owner = JsonDocument.Parse(JsonSerializer.Serialize(session.Observe("alpha"),
                NEngine.Host.Fitting.FitEvalContract.Json));
            using var memory = JsonDocument.Parse(owner.RootElement.GetProperty("memory").GetString()!);
            Assert.Equal(JsonValueKind.Null, memory.RootElement.GetProperty("groups").ValueKind);
            using var observation = JsonDocument.Parse(JsonSerializer.Serialize(session.Observe("eta"),
                NEngine.Host.Fitting.FitEvalContract.Json));
            Assert.Contains(observation.RootElement.GetProperty("observation").GetProperty("ships").EnumerateArray(),
                e => e.GetProperty("id").GetString() == survivor && e.GetProperty("state").GetString() == "abandoned");
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); }
    }
}
