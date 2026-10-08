using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

[Collection("Combat")]
public sealed class CombatCommandTests
{
    [Theory]
    [InlineData(RepairLayer.Shield)]
    [InlineData(RepairLayer.Armor)]
    [InlineData(RepairLayer.Hull)]
    public void Same_event_repairs_are_clamped_by_the_owner_in_command_order(RepairLayer layer)
    {
        var ship = CombatTestScenarios.Ship("zeta", 100, []) with
        {
            Shield = new(100, 95, new(1, 1, 1, 1)), Armor = new(100, 95, new(1, 1, 1, 1)),
            Hull = new(100, 95, new(1, 1, 1, 1)),
        };
        var combat = CombatAdmission.Compile(new(17, [ship])).Value!.Definition;
        var simulation = New(combat, new RepairFactory(layer, false));
        var saved = simulation.Capture();
        simulation.AdvanceTo(0);
        var events = simulation.DrainEvents().Where(e => e.Code == (int)EveEvent.RepairApplied).ToArray();
        Assert.Equal(new[] { 4d, 1d, 0d }, events.Select(e => e.Value));
        Assert.All(events, e =>
        {
            Assert.Equal(0, e.CauseSequence);
            Assert.Equal(new ModuleId(1), e.Module);
        });
        var hp = simulation.Api<DefenseApi>(new(1)).Hitpoints(new(0, 0), 0);
        Assert.Equal(100, layer == RepairLayer.Shield ? hp.Shield : layer == RepairLayer.Armor ? hp.Armor : hp.Hull);
        var hash = simulation.StateHash();
        simulation.Restore(saved);
        simulation.AdvanceTo(0);
        Assert.Equal(hash, simulation.StateHash());
    }

    [Fact]
    public void Unknown_defense_wire_code_is_not_interpreted_as_damage()
    {
        var combat = CombatAdmission.Compile(new(17, [CombatTestScenarios.Ship("zeta", 100, [])])).Value!.Definition;
        var simulation = New(combat, new RepairFactory(RepairLayer.Hull, true));
        Assert.Equal(KernelFault.Registration,
            Assert.Throws<KernelFaultException>(() => simulation.AdvanceTo(0)).Fault);
    }

    [Fact]
    public void Multiple_activations_observe_the_previous_capacitor_payment()
    {
        var input = CombatTestScenarios.Duel();
        var admitted = CombatAdmission.Compile(input with
        {
            Ships = [input.Ships[0] with { Modules = [
                CombatTestScenarios.Gun("a") with { CapacitorCost = 60 },
                CombatTestScenarios.Gun("b") with { CapacitorCost = 60 },
            ] }, input.Ships[1]],
        });
        var simulation = new Simulation(admitted.Value!.Simulation);
        simulation.AdvanceTo(0);
        var events = simulation.DrainEvents();
        Assert.Single(events, e => e.Code == (int)EveEvent.Activated);
        var failure = Assert.Single(events, e => e.Code == (int)EveEvent.ActivationFailed);
        Assert.Equal((int)EveReason.InsufficientCapacitor, failure.Reason);
        Assert.Equal(40, simulation.Api<CapacitorApi>(new(0)).Amount(new(0, 0), 0));
    }

    private static Simulation New(CombatDefinition combat, IModuleFactory producer)
    {
        var result = SimulationAdmission.Compile(new(1, 1, EvePhases.Count, 8, 64,
            [producer, new DefenseFactory(combat)],
            [new(0, EvePhases.Id(EvePhase.ActivationRepair), 0, new(0), 0, EntityId.None, 0, 0)],
            EvePhases.Policies()));
        Assert.True(result.Accepted);
        return new(result.Value!);
    }

    private sealed class RepairFactory(RepairLayer layer, bool invalid) : IModuleFactory
    {
        public ModuleId Id => new(0);
        public ISimulationModule Create() => new RepairProducer(layer, invalid);
    }

    private sealed class RepairProducer(RepairLayer layer, bool invalid) : ISimulationModule
    {
        private DefenseCommands defense = null!;
        public void Initialize(ModuleContext context) { }
        public void Bind(ModuleContext context) => defense = DefenseCommands.Bind(context);
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            var ship = new EntityId(0, 0);
            var cause = context.Emit((int)EveEvent.Activated, ship, ship, EntityId.None, 0);
            if (invalid) context.Send(new(1), new(ship, ship, EntityId.None, 999, cause, 4));
            else for (var i = 0; i < 3; i++) defense.Repair(ship, ship, EntityId.None, cause, layer, 4);
        }
    }
}
