using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Station;
using NEngine.World;
using WorldModel = NEngine.World.World;

namespace NEngine.Host;

/// <summary>Cold World boundary adapter. Kernel ticks remain independent of inventory/service orchestration.</summary>
public sealed class StationCombatSession
{
    private static readonly PartyId Controller = new(1);
    public WorldModel World { get; } = new();
    public Simulation Kernel { get; }
    public CombatDefinition Definition { get; }
    public Partition Partition { get; }
    public GlobalId Station { get; }
    public GlobalId[] Ships { get; }
    public StationApi State { get; }

    public StationCombatSession(CombatScenario scenario) : this(Admit(scenario)) { }

    private static CombatSession Admit(CombatScenario scenario)
    {
        var admitted = CombatAdmission.Compile(scenario);
        if (!admitted.Accepted || !admitted.Value!.Definition.StationLifecycle)
            throw new InvalidDataException($"Station admission: {admitted.Error} at {admitted.Location}");
        return admitted.Value;
    }

    public StationCombatSession(CombatSession admitted)
    {
        Definition = admitted.Definition;
        Kernel = new(admitted.Simulation);
        State = Kernel.Api<StationApi>(StationFactory.Module);
        Station = World.NewGlobalId();
        Partition = World.Add(new(0), new KernelAdapter(Kernel), new StationBoundary(this));
        Ships = new GlobalId[Definition.Ships.Length];
        for (var s = 0; s < Ships.Length; s++)
        {
            Ships[s] = World.NewGlobalId();
            Partition.Map(Ships[s], Definition.Ship(s));
            Partition.SetControl(Ships[s], new(Controller, Controller, ControlSource.Manual));
            var fit = Definition.Ships[s].Station!;
            Partition.Inventory.Add(Ships[s], fit.ChargeTypeId, fit.InitialQuantity);
        }
    }

    public CommandResult Submit(int ship, StationCommand command, long quantity = 0, int target = -1,
        double throttle = 1) => Partition.Submit(new(Controller, Ships[ship], (int)command,
            target >= 0 ? Ships[target] : Station, A: quantity, Value: throttle));

    /// <summary>Consumes the journal once, preserving raw facts alongside typed C9 lifecycle payloads.</summary>
    public StationEventBatch DrainEvents()
    {
        var events = Kernel.DrainEvents();
        return new(events, StationLifecycleEvents.Project(events, Partition, Station, Definition));
    }

    private sealed class KernelAdapter(Simulation simulation) : IPartitionSimulation
    {
        public long TimeUs => simulation.TimeUs;
        public void AdvanceTo(long timeUs) => simulation.AdvanceTo(timeUs);
        public bool Enqueue(IReadOnlyList<EventSeed> seeds)
        {
            var admitted = FutureInputAdmission.Compile(simulation.Definition, TimeUs, seeds);
            if (admitted.Value is null) throw new InvalidDataException("Invalid station command event.");
            return simulation.Enqueue(admitted.Value);
        }
        public object Capture() => simulation.Capture();
        public void Restore(object snapshot) => simulation.Restore((NEngine.Kernel.Runtime.WorldSnapshot)snapshot);
        public string StateHash() => simulation.StateHash();
    }

    private sealed class StationBoundary(StationCombatSession session) : IPartitionRules
    {
        private readonly StationCommandAdmission commands = new(session.Definition, session.State, session.Station);
        public IReadOnlyList<EventSeed>? Translate(IPartitionContext context, Command command) =>
            commands.Translate(context, command);

        public object Observe(IPartitionContext context, PartyId observer, IReadOnlyList<GlobalId> visible)
        {
            var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
            foreach (var id in visible)
            {
                context.TryLocal(id, out var local);
                var ordinal = session.Definition.ShipOrdinal(local);
                var parameters = session.Definition.Ships[ordinal].Station!;
                var row = session.State.Read(local);
                var path = session.Definition.Name(local) + "/";
                result[path + "docked"] = row.Docked ? 1 : 0;
                result[path + "sessionUntilUs"] = row.SessionUntilUs;
                result[path + "protectionUntilUs"] = row.ProtectionUntilUs;
                result[path + "invulnerable"] = session.State.Invulnerable(local, context.TimeUs) ? 1 : 0;
                result[path + "serviceUntilUs"] = row.ServiceUntilUs;
                result[path + "quantity"] = context.Inventory.Quantity(id, parameters.ChargeTypeId);
                result[path + "runtimeQuantity"] = row.Quantity;
                result[path + "transferred"] = row.Transferred;
                result[path + "capacity"] = parameters.Capacity;
                result[path + "cargoCapacity"] = parameters.CargoCapacity;
                result[path + "chargeVolume"] = parameters.ChargeVolume;
                result[path + "accepted"] = row.Accepted;
                result[path + "rejected"] = row.Rejected;
            }
            return result;
        }

        public void Complete(IPartitionContext context, ServiceJob job) => commands.Complete(context, job);
        public void Receive(IPartitionContext context, Mail mail) =>
            throw new InvalidOperationException("C9 station scenario has no inter-partition mail.");
    }
}
