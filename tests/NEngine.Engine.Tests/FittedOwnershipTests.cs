using System.Reflection;
using NEngine.Host;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FittedOwnershipTests
{
    private static CombatSession Session(string name) => CombatAdmission.Compile(CombatCase.Read(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "cases/combat/combat-" + name + ".json"))
        .Input.Scenario(Shared.Data)).Value!;

    [Theory]
    [InlineData("turret-transversal", 0)]
    [InlineData("sensor-damp", 10000000)]
    [InlineData("tracking-disruption", 10000000)]
    [InlineData("warp-disruption", 5000000)]
    [InlineData("stasis-web", 5000000)]
    [InlineData("target-painter", 5000000)]
    [InlineData("remote-armor", 9000000)]
    [InlineData("remote-shield", 8000000)]
    public void All_paths_register_attributes_only_at_the_fitted_owner_and_restore_that_view(string name, long time)
    {
        var session = Session(name);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(time);
        var snapshot = sim.Capture();
        // Inspect opaque storage only in this ownership regression; no Kernel API/snapshot contract change.
        var tables = (object[][])typeof(WorldSnapshot).GetProperty("Tables",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(snapshot)!;
        var states = Assert.IsType<AttributeState.Snapshot[]>(
            Assert.Single(tables.SelectMany(t => t).OfType<AttributeState.Snapshot[]>()));
        Assert.Same(states, tables[(int)EveModule.Fitted][0]);
        Assert.Equal(session.Definition.Ships.ToArray().Count(s => s.Fitted is not null), states.Count(s => s != null));
        var view = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var ship = session.Definition.Ship(1);
        var signature = view.Signature(ship);
        var range = view.LockRange(ship);
        var hash = sim.StateHash();
        sim.AdvanceTo(name == "turret-transversal" ? 1 : 60000000); // C2 observes only the first volley.
        sim.Restore(snapshot);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(signature, view.Signature(ship));
        Assert.Equal(range, view.LockRange(ship));
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(signature, fork.Api<FittedApi>(EveModules.Id(EveModule.Fitted)).Signature(ship));
        Assert.Equal(range, fork.Api<FittedApi>(EveModules.Id(EveModule.Fitted)).LockRange(ship));
    }

    [Fact]
    public void Targeting_and_actual_turret_consume_commands_settled_by_the_same_owner()
    {
        var definition = Session("tracking-disruption").Definition;
        // Trusted module contract probe, not a newly admitted active-disrupted or mixed-EWAR combat scenario.
        var admitted = SimulationAdmission.Compile(new(definition.EntityCount, definition.EntityCount,
            EvePhases.Count, 32, 256, [new CapacitorFactory(definition), new DefenseFactory(definition),
                new SpaceFactory(definition), new TargetingFactory(definition), new TurretFactory(definition),
                new RepairFactory(definition), new FittedFactory(definition), new ProbeFactory(definition)],
            [], EvePhases.Policies())).Value!;
        var sim = new Simulation(admitted);
        var ship = definition.Ship(1);
        var target = definition.Ship(0);
        var turret = definition.Module(1);
        var view = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var locks = sim.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        Assert.Equal(EveReason.None, locks.Failure(ship, target));
        sim.AdvanceTo(1000000);
        Assert.Equal(EveReason.OutOfRange, locks.Failure(ship, target));
        var saved = sim.Capture();
        sim.AdvanceTo(2000000);
        Assert.Equal(EveReason.None, locks.Failure(ship, target));
        var space = sim.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var angular = TurretMath.Angular(space.Read(ship).Position, space.Read(ship).Velocity,
            space.Read(target).Position, space.Read(target).Velocity, out var distance);
        ref readonly var module = ref definition.ModuleOf(turret);
        var chance = TurretMath.Chance(distance, angular, view.Signature(target), view.Optimal(turret),
            view.Tracking(turret), module.SignatureResolution, view.Falloff(turret));
        var immutable = TurretMath.Chance(distance, angular, definition.Ships[0].SignatureRadius,
            module.Range, module.Tracking, module.SignatureResolution, module.Falloff);
        var expected = TurretMath.Roll(chance, module.HitSample!.Sample(1), module.Damage);
        Assert.NotEqual(immutable, chance);
        var events = sim.DrainEvents();
        Assert.Equal(expected.Applied, Assert.Single(events, e => e.Code == (int)EveEvent.TurretResolved).Value);
        var hash = sim.StateHash();
        sim.Restore(saved);
        sim.AdvanceTo(2000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(admitted);
        fork.Restore(saved);
        fork.AdvanceTo(2000000);
        Assert.Equal(hash, fork.StateHash());
        Assert.Equal(events, fork.DrainEvents());
    }

    private sealed class ProbeFactory(CombatDefinition definition) : IModuleFactory
    {
        public ModuleId Id => new(7);
        public ISimulationModule Create() => new Probe(definition);
    }

    private sealed class Probe(CombatDefinition definition) : ISimulationModule
    {
        private FittedCommands commands = null!;
        public void Initialize(ModuleContext context)
        {
            for (var step = 1; step <= 2; step++)
                context.Schedule(new(step * 1000000, EvePhases.Id(EvePhase.OrdinaryActivation), -1,
                    context.Id, step, EntityId.None, 0, 0));
        }
        public void Bind(ModuleContext context) => commands = FittedCommands.Bind(context, definition);
        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            var ship = definition.Ship(1);
            commands.SetBase(ship, definition.Ships[1].Fitted!.RangeSlot, item.Data.Code == 1 ? 1 : 100000);
            if (item.Data.Code == 1) return;
            var turret = definition.Module(1);
            var slots = definition.ModuleOf(turret).TurretSlots!;
            commands.SetBase(ship, slots.Tracking, 400);
            commands.SetBase(ship, slots.Optimal, 20000);
            commands.SetBase(ship, slots.Falloff, 10000);
            commands.SetBase(definition.Ship(0), definition.Ships[0].Fitted!.SignatureSlot, 400);
            // Existing trusted kinematic command (Velocity=4), without changing combat motion admission.
            context.Send(EveModules.Id(EveModule.Space), new(ship, ship, EntityId.None, 4, 0, 0, 0, 100, 0));
            context.Schedule(new(context.TimeUs, context.Phase, turret.Index, EveModules.Id(EveModule.Turrets),
                1, turret, 0, 0)); // One direct consumer probe; no EWAR lifecycle factory runs in this harness.
        }
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
    }
}
