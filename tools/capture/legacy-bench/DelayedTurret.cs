using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Fitted;

// Benchmark adapter only: preserve legacy's first paid shot at t=1s with completed scenario-given locks.
// This is NOT a lock-acquisition implementation; no combat arithmetic is supplied here.
internal sealed class DelayedTurret(IModuleFactory inner, long firstActivationUs) : IModuleFactory
{
    public ModuleId Id => inner.Id;
    public ISimulationModule Create() => new Driver(inner.Create(), firstActivationUs);

    internal static CombatSession Wrap(CombatSession session, long firstActivationUs)
    {
        var original = session.Simulation;
        var definition = session.Definition;
        IModuleFactory[] factories = [new CapacitorFactory(definition), new DefenseFactory(definition),
            new SpaceFactory(definition), new TargetingFactory(definition),
            new DelayedTurret(new TurretFactory(definition), firstActivationUs), new RepairFactory(definition),
            new FittedFactory(definition)];
        var input = new SimulationInput(original.EntityCapacity, original.InitialEntities, original.PhaseCount,
            original.MaxEvents, original.BoundaryBudget, factories, [], EvePhases.Policies(),
            original.MaxBufferedEvents);
        var admitted = SimulationAdmission.Compile(input);
        return new(session.Definition, admitted.Value ?? throw new InvalidDataException(admitted.Location));
    }

    private sealed class Driver(ISimulationModule inner, long firstActivationUs) : ISimulationModule
    {
        public void Initialize(ModuleContext context) => inner.Initialize(context);
        public void Bind(ModuleContext context) => inner.Bind(context);
        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            if (item.Data.TimeUs == 0) context.Schedule(item.Data with { TimeUs = firstActivationUs });
            else inner.Handle(item, context);
        }
        public void Apply(in DeferredCommand command, ModuleContext context) => inner.Apply(command, context);
        public void Settle(ModuleContext context) => inner.Settle(context);
    }
}
