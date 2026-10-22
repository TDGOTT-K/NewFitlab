using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NEngine.Host;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Targeting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class LowCapacityThermalTests
{
    private static string Evidence => Path.Combine(ScenarioStdioClient.Root, "cases/diagnostics/726/captures");

    [Theory]
    [InlineData(0.9, 8373.75), InlineData(0.2, 0), InlineData(3.0 / 13, 0)]
    public void Native_armor_and_derived_hull_rule_drive_real_consumers_and_restore(double fraction, double hull)
    {
        var control = Control(fraction, out var native);
        var admitted = control.Compile(Shared.Data);
        Simulation Start()
        {
            var sim = new Simulation(admitted.Simulation);
            Assert.True(sim.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 0,
                control.Commands(admitted.Definition)).Value!));
            return sim;
        }
        var owner = admitted.Definition.Ship(1); // boundary, owner, target: original native identities.
        var sim = Start();
        var defense = sim.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        sim.AdvanceTo(36424999);
        Assert.Equal(18190.85, defense.Hitpoints(owner, 36424999).Armor, 7);
        var beforeHull = defense.Hitpoints(owner, 36424999).Hull;
        sim.AdvanceTo(36425000);
        Assert.Equal(10312.5, defense.Capacity(owner, RepairLayer.Armor));
        Assert.Equal(10312.5, defense.Hitpoints(owner, 36425000).Armor);
        Assert.Equal(beforeHull, defense.Hitpoints(owner, 36425000).Hull);
        sim.AdvanceTo(105275000);
        Assert.Equal(9625, defense.Capacity(owner, RepairLayer.Hull));
        Assert.Equal(hull, defense.Hitpoints(owner, 105275000).Hull);
        Assert.Equal(hull != 0, defense.InSpace(owner));
        if (hull == 0)
            Assert.False(sim.Api<TargetingApi>(EveModules.Id(EveModule.Targeting))
                .Contains(admitted.Definition.Ship(2), owner));
        if (fraction == 0.9)
        {
            // Original native hull stays stale: it is NOT the expected result for the new hull consumer.
            var last = native["frames"]!.AsArray().Last()!["ships"]!.AsArray()
                .Single(s => s!["id"]!.GetValue<string>() == "owner")!;
            Assert.Equal(9625, last["capacityProbe"]!["ship/9"]!["value"]!.GetValue<double>());
            Assert.Equal(12512.5, last["hull"]!["defense"]!["layers"]![2]!["capacity"]!.GetValue<double>());
            var comparison = Start();
            foreach (var frame in native["frames"]!.AsArray())
            {
                var time = frame!["timeUs"]!.GetValue<long>(); comparison.AdvanceTo(time);
                var armor = frame["ships"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == "owner")!
                    ["hull"]!["defense"]!["layers"]![1]!;
                var api = comparison.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
                Assert.Equal(armor["capacity"]!.GetValue<double>(), api.Capacity(owner, RepairLayer.Armor));
                Assert.Equal(armor["hitpoints"]!.GetValue<double>(), api.Hitpoints(owner, time).Armor, 7);
            }
        }
        foreach (var checkpoint in new[] { 36424999L, 36425000L, 105274999L, 105275000L })
        {
            sim = Start(); sim.AdvanceTo(checkpoint);
            var snapshot = sim.Capture(); sim.AdvanceTo(180000000); sim.Restore(snapshot);
            using (var allocation = new AllocationMeasurement())
            { sim.AdvanceTo(180000000); Assert.Equal(0, allocation.AllocatedBytes); }
            var hash = sim.StateHash(); var events = sim.DrainEvents();
            var restored = Start(); restored.Restore(snapshot); restored.AdvanceTo(180000000);
            Assert.Equal(hash, restored.StateHash()); Assert.Equal(events, restored.DrainEvents());
            Assert.Equal(hull, restored.Api<DefenseApi>(EveModules.Id(EveModule.Defense))
                .Hitpoints(owner, 180000000).Hull);
            Assert.Equal(hull == 0 ? 1 : 0, events.Count(e => e.Code == (int)EveEvent.ShipDestroyed));
            Assert.Contains(events, e => e.TimeUs == 172000000
                && e.Code == (int)(hull == 0 ? EveEvent.CommandRejected : EveEvent.CommandAccepted));
        }
    }

    [Theory, InlineData(0.9, 8273.75), InlineData(0.2, 0)]
    public void Later_damage_and_repairs_use_new_capacities_and_cannot_resurrect_depletion(double fraction,
        double damagedHull)
    {
        var control = Control(fraction, out _); var combat = control.Compile(Shared.Data);
        var prior = combat.Simulation; var owner = combat.Definition.Ship(1);
        // Add an authored DefenseCommands producer without widening any public game/admission API.
        var factories = (IModuleFactory[])typeof(AdmittedSimulation).GetProperty("Modules",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(prior)!;
        var admitted = SimulationAdmission.Compile(new(prior.EntityCapacity, prior.InitialEntities,
            prior.PhaseCount, prior.MaxEvents + 4, prior.BoundaryBudget,
            [.. factories, new DamageRepairProbe(new(factories.Length), owner)], [], EvePhases.Policies())).Value!;
        var sim = new Simulation(admitted);
        Assert.True(sim.Enqueue(FutureInputAdmission.Compile(admitted, 0, control.Commands(combat.Definition)).Value!));
        sim.AdvanceTo(106000000); var snapshot = sim.Capture();
        var api = sim.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        sim.AdvanceTo(107000000); Assert.Equal(damagedHull, api.Hitpoints(owner, 107000000).Hull, 7);
        sim.AdvanceTo(108000000);
        Assert.Equal(fraction == 0.9 ? 9625 : 0, api.Hitpoints(owner, 108000000).Hull);
        if (fraction == 0.9) Assert.Equal(10312.5, api.Hitpoints(owner, 108000000).Armor);
        var hash = sim.StateHash(); var events = sim.DrainEvents();
        sim.Restore(snapshot); sim.AdvanceTo(108000000);
        Assert.Equal(hash, sim.StateHash()); Assert.Equal(events, sim.DrainEvents());
    }

    private sealed class DamageRepairProbe(ModuleId id, EntityId ship) : IModuleFactory, ISimulationModule
    {
        private DefenseCommands commands = null!;
        private DefenseApi api = null!;
        public ModuleId Id => id;
        public ISimulationModule Create() => new DamageRepairProbe(id, ship);
        public void Initialize(ModuleContext c)
        {
            for (var code = 0; code < 2; code++)
                c.Schedule(new(107000000 + code * 1000000, EvePhases.Id(EvePhase.OrdinaryActivation),
                    0, c.Id, code, ship, 0, 0));
        }
        public void Bind(ModuleContext c)
        { commands = DefenseCommands.Bind(c); api = c.Api<DefenseApi>(EveModules.Id(EveModule.Defense)); }
        public void Handle(in ScheduledEvent e, ModuleContext c)
        {
            if (e.Data.Code == 0)
            {
                var hp = api.Hitpoints(ship, c.TimeUs);
                var amount = hp.Shield / api.Resonances(ship, RepairLayer.Shield).Em
                    + hp.Armor / api.Resonances(ship, RepairLayer.Armor).Em
                    + 100 / api.Resonances(ship, RepairLayer.Hull).Em;
                commands.Damage(ship, ship, EntityId.None, 0, amount, new(1, 0, 0, 0));
            }
            else
                foreach (var layer in new[] { RepairLayer.Armor, RepairLayer.Hull })
                    commands.Repair(ship, ship, EntityId.None, 0, layer, 1000000);
        }
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
    }

    private static HeatCombatCase Control(double fraction, out JsonNode native)
    {
        using var stream = new GZipStream(File.OpenRead(Path.Combine(Evidence,
            "burst-admitted/stdout.json.gz")), CompressionMode.Decompress);
        using var bytes = new MemoryStream(); stream.CopyTo(bytes);
        Assert.Equal("24541dd07cdb16c499c802fed51c63957f0f52420ea7d4aa6ea20fe43e8f1d22",
            Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray())));
        native = JsonNode.Parse(bytes.ToArray())!;
        var setup = JsonNode.Parse(File.ReadAllText(Path.Combine(Evidence, "burst-admitted/setup.json")))!;
        var input = native["input"]!.DeepClone(); input["locks"] = setup["locks"]!.DeepClone();
        input["ships"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == "owner")!
            ["participant"]!["hullFraction"] = fraction;
        const string id = "low-capacity-authored-lifecycle";
        var fixture = new JsonObject { ["id"] = id, ["schemaVersion"] = 21, ["partition"] = 0,
            ["group"] = "authored-regression-not-native-reference",
            ["ruleset"] = "eve-sde-3503375-combat-slice-v1", ["input"] = input,
            ["observeAtUs"] = setup["observeAtUs"]!.DeepClone() };
        var directory = Directory.CreateTempSubdirectory("ne726-");
        try
        {
            var file = Path.Combine(directory.FullName, id + ".json");
            File.WriteAllText(file, fixture.ToJsonString());
            return HeatCombatCase.Read(file);
        }
        finally { directory.Delete(true); }
    }
}
