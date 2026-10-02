using System.Collections.Generic;
using NEngine.Kernel.Attributes;

namespace NEngine.Kernel.Runtime;

public sealed class ModuleContext
{
    private readonly Simulation simulation;
    private readonly List<object> views = [];
    internal readonly List<ITableState> Tables = [];
    private bool registering = true;

    internal ModuleContext(Simulation simulation, ModuleId id)
    {
        this.simulation = simulation;
        Id = id;
    }

    public ModuleId Id { get; }
    public int EntityCapacity => simulation.Definition.EntityCapacity;
    public long TimeUs => simulation.TimeUs;
    public PhaseId Phase => simulation.Phase;

    public TableWriter<T> CreateTable<T>(IRowCodec<T> codec) where T : unmanaged
    {
        if (!registering) throw new KernelFaultException(KernelFault.Registration);
        var table = new TableWriter<T>(EntityCapacity, codec, simulation.Entities);
        views.Add(table.View);
        Tables.Add(table.State);
        return table;
    }

    public ITableView<T> ReadTable<T>(ModuleId owner, int table) where T : unmanaged =>
        (ITableView<T>)simulation.Context(owner).views[table];

    public AttributeTableWriter CreateAttributeTable()
    {
        if (!registering) throw new KernelFaultException(KernelFault.Registration);
        var table = new AttributeTableWriter(EntityCapacity, simulation.Entities);
        views.Add(table.View);
        Tables.Add(table.State);
        return table;
    }

    public IAttributeView ReadAttributes(ModuleId owner, int table) =>
        (IAttributeView)simulation.Context(owner).views[table];

    public void Schedule(EventSeed seed) => simulation.Schedule(seed);
    public TimerHandle ScheduleTimer(EventSeed seed) => simulation.Schedule(seed);
    public bool CancelTimer(TimerHandle handle) => simulation.CancelTimer(handle);
    public bool IsTimerPending(TimerHandle handle) => simulation.IsTimerPending(handle);
    public long Emit(int code, EntityId source, EntityId target, double value, long causeSequence = -1) =>
        simulation.Emit(Id, code, source, target, causeSequence, value);
    public bool IsAlive(EntityId entity) => simulation.Entities.IsAlive(entity);
    public EntityId CreateEntity() => simulation.Entities.Create();
    public void DestroyEntity(EntityId entity) => simulation.DestroyEntity(entity);

    public void Send(ModuleId receiver, EntityId source, EntityId target, int code, long token, double value) =>
        simulation.Send(receiver, Id, source, target, code, token, value);

    internal void Seal() => registering = false;
}
