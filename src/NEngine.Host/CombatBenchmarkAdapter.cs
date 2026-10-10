using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Host;

/// <summary>Benchmark-only driver: cyclic thrust keeps fleets dense; phase offsets affect only first cycles.</summary>
internal static class CombatBenchmarkAdapter
{
    // Normalize a point on a square perimeter: one deterministic revolution without platform trigonometry.
    internal static Vec3 UnitTurn(double turn)
    {
        var quarter = turn * 4;
        var segment = (int)DetMath.Floor(quarter);
        var t = quarter - segment;
        var vector = segment switch
        {
            0 => new Vec3(1 - t, t, 0),
            1 => new Vec3(-t, 1 - t, 0),
            2 => new Vec3(t - 1, -t, 0),
            3 => new Vec3(t, t - 1, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(turn)),
        };
        return vector * (1 / vector.Length());
    }

    internal static CombatSession Wrap(CombatSession session, bool staggered)
    {
        var definition = session.Definition;
        IModuleFactory[] factories =
        [
            new CapacitorFactory(definition), new DefenseFactory(definition),
            new DriverFactory(new SpaceFactory(definition), definition, false, true),
            new TargetingFactory(definition),
            new DriverFactory(new TurretFactory(definition), definition, staggered, false),
            new DriverFactory(new RepairFactory(definition), definition, staggered, false),
            new FittedFactory(definition),
        ];
        var original = session.Simulation;
        var admitted = SimulationAdmission.Compile(new(original.EntityCapacity, original.InitialEntities,
            original.PhaseCount, original.MaxEvents, original.BoundaryBudget, factories, [], EvePhases.Policies(),
            original.MaxBufferedEvents));
        return new(definition, admitted.Value ?? throw new InvalidOperationException(admitted.Location));
    }

    private sealed class DriverFactory(IModuleFactory inner, CombatDefinition definition, bool staggered,
        bool steer) : IModuleFactory
    {
        public ModuleId Id => inner.Id;
        public ISimulationModule Create() => new Driver(inner.Create(), definition, staggered, steer);
    }

    private sealed class Driver(ISimulationModule inner, CombatDefinition definition, bool staggered,
        bool steer) : ISimulationModule
    {
        private SpaceCommands commands = null!;
        public void Initialize(ModuleContext context) => inner.Initialize(context);
        public void Bind(ModuleContext context)
        {
            inner.Bind(context);
            if (steer) commands = SpaceCommands.Bind(context);
        }

        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            if (staggered && item.Data.TimeUs == 0)
            {
                ref readonly var module = ref definition.ModuleOf(item.Data.Entity);
                var offset = module.CycleUs * module.Ship / definition.Ships.Length;
                if (offset > 0)
                {
                    context.Schedule(item.Data with { TimeUs = offset });
                    return;
                }
            }
            inner.Handle(item, context);
            if (!steer) return;
            var rotation = UnitTurn((context.TimeUs % 60_000_000) / 60_000_000.0);
            var cos = rotation.X;
            var sin = rotation.Y;
            for (var i = 0; i < definition.Ships.Length; i++)
            {
                var thrust = definition.Ships[i].Motion!.Thrust;
                commands.SetThrust(definition.Ship(i),
                    new(thrust.X * cos - thrust.Y * sin, thrust.X * sin + thrust.Y * cos, 0));
            }
        }

        public void Apply(in DeferredCommand command, ModuleContext context) => inner.Apply(command, context);
        public void Settle(ModuleContext context) => inner.Settle(context);
    }
}
