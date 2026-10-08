using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Defense;
using Xunit;
using Frozen = NEngine.Core;

namespace NEngine.Integration.Tests.Combat;

[Collection("Combat")]
public sealed class DamageBatchOrderTests
{
    [Fact]
    public void Target_arrival_and_decimal_cause_orders_preserve_frozen_layer_damage_bits()
    {
        // Arrival sum = 1e16, but ordinal causes "10", "12", "2" sum to 1e16+2.
        // An interleaved second target also detects accidental sorting of DamageRequested by source/cause.
        var hits = new Hit[] { new(0, 2, 1, 1e16), new(1, 0, 0, 9), new(0, 2, 9, 1),
            new(1, 0, 2, 7), new(0, 2, 11, 1) };
        var fitted = Enumerable.Range(0, 6).Select(i => CombatTestScenarios.Gun("gun-" + i)
            with { Active = false }).ToArray();
        var input = new CombatScenario(17, [CombatTestScenarios.Ship("alpha", 1e16 + 128, fitted),
            CombatTestScenarios.Ship("beta", 1e16 + 128, []), CombatTestScenarios.Ship("zeta", 1e16 + 128, [])]);
        var combat = CombatAdmission.Compile(input).Value!.Definition;
        var admitted = SimulationAdmission.Compile(new(combat.EntityCount, combat.EntityCount,
            EvePhases.Count, 8, 128, [new ProducerFactory(hits), new DefenseFactory(combat)],
            [new(0, EvePhases.Id(EvePhase.OrdinaryActivation), 0, new(0), 0, EntityId.None, 0, 0)],
            EvePhases.Policies()));
        Assert.True(admitted.Accepted);
        var simulation = new Simulation(admitted.Value!);
        simulation.AdvanceTo(0);
        var events = simulation.DrainEvents();
        var actualRequests = events.Where(e => e.Code == (int)EveEvent.DamageRequested)
            .Select(e => new Hit(e.Source.Index, e.Target.Index, e.CauseSequence, e.Value)).ToArray();
        Assert.Equal(hits.OrderBy(h => combat.Name(new(h.Target, 0)), StringComparer.Ordinal), actualRequests);
        var defense = simulation.Api<DefenseApi>(new(1));
        foreach (var group in hits.GroupBy(h => h.Target))
        {
            var expectedVector = Frozen.DamageVector.Zero;
            foreach (var hit in group.OrderBy(h => combat.Name(new(h.Source, 0)), StringComparer.Ordinal)
                .ThenBy(h => (h.Cause + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    StringComparer.Ordinal))
                expectedVector += Frozen.DamageVector.From(hit.Amount, new(1, 0, 0, 0));
            var ship = combat.Ships[group.Key];
            var expected = Frozen.LayeredDamage.Apply(new(Frozen.LayeredDamage.RuleVersion,
                [Layer("shield", ship.Shield), Layer("armor", ship.Armor), Layer("hull", ship.Hull)]),
                expectedVector);
            var actual = defense.Hitpoints(new(group.Key, 0), 0);
            Assert.Equal(Bits(expected.Defense.Layers[0].Hitpoints), Bits(actual.Shield));
            Assert.Equal(Bits(expected.Defense.Layers[1].Hitpoints), Bits(actual.Armor));
            Assert.Equal(Bits(expected.Defense.Layers[2].Hitpoints), Bits(actual.Hull));
        }
        Assert.Equal(126d, defense.Hitpoints(new(2, 0), 0).Hull);
        Assert.Equal(2, defense.Work.Targets);
        Assert.Equal(hits.Length, defense.Work.Hits);
    }

    private static Frozen.DefenseLayer Layer(string name, LayerDefinition layer) =>
        new(name, layer.Capacity, layer.Hitpoints, new(layer.Resonances.Em, layer.Resonances.Explosive,
            layer.Resonances.Kinetic, layer.Resonances.Thermal));

    private static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);
    private sealed record Hit(int Source, int Target, long Cause, double Amount);

    private sealed class ProducerFactory(Hit[] hits) : IModuleFactory
    {
        public ModuleId Id => new(0);
        public ISimulationModule Create() => new Producer(hits);
    }

    private sealed class Producer(Hit[] hits) : ISimulationModule
    {
        private DefenseCommands defense = null!;
        public void Initialize(ModuleContext context) { }
        public void Bind(ModuleContext context) => defense = DefenseCommands.Bind(context);
        public void Settle(ModuleContext context) { }
        public void Apply(in DeferredCommand command, ModuleContext context) { }

        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            for (var i = 0; i < 12; i++) context.Emit(0, EntityId.None, EntityId.None, EntityId.None, 0);
            foreach (var hit in hits)
                defense.Damage(new(hit.Source, 0), new(hit.Target, 0), EntityId.None,
                    hit.Cause, hit.Amount, new(1, 0, 0, 0));
        }
    }
}
