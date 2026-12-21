using System;
using System.Collections.Generic;
using NEngine.Kernel.Attributes;

namespace NEngine.Kernel.Runtime;

public sealed class ModuleContext
{
    private readonly Simulation simulation;
    private readonly List<object> views = [];
    private readonly Dictionary<Type, object> apis = [];
    internal readonly List<ITableState> Tables = [];
    internal readonly List<IBoundaryScratch> Scratch = [];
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

    /// <summary>
    /// Scratch that exists only while one boundary runs (for example hits collected until a batch phase).
    /// It must be drained before the boundary closes; the kernel enforces that and empties it on restore.
    /// </summary>
    public BoundaryBuffer<T> CreateBoundaryBuffer<T>(int capacity) where T : unmanaged
    {
        if (!registering) throw new KernelFaultException(KernelFault.Registration);
        var buffer = new BoundaryBuffer<T>(capacity);
        Scratch.Add(new BoundaryScratch<T>(buffer));
        return buffer;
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

    /// <summary>
    /// Publishes this module's read-only API during Initialize. Other modules obtain it once in Bind with
    /// <see cref="Api{T}"/>. The API object must only read this module's own tables.
    /// </summary>
    public void Publish<T>(T api) where T : class
    {
        if (!registering || !apis.TryAdd(typeof(T), api)) throw new KernelFaultException(KernelFault.Registration);
    }

    /// <summary>Typed read API of another module. Call in Bind and keep the reference; never per event.</summary>
    public T Api<T>(ModuleId owner) where T : class => simulation.Context(owner).Published<T>();

    internal T Published<T>() where T : class =>
        apis.TryGetValue(typeof(T), out var api) ? (T)api : throw new KernelFaultException(KernelFault.Registration);

    public void Schedule(EventSeed seed) => simulation.Schedule(seed);
    public TimerHandle ScheduleTimer(EventSeed seed) => simulation.Schedule(seed);
    public bool CancelTimer(TimerHandle handle) => simulation.CancelTimer(handle);
    public bool IsTimerPending(TimerHandle handle) => simulation.IsTimerPending(handle);

    /// <summary>Appends one output fact. Subject is what the fact is about; reason is a module-declared code.</summary>
    public long Emit(int code, EntityId source, EntityId target, EntityId subject, double value,
        long causeSequence = -1, int reason = 0) =>
        simulation.Emit(Id, code, source, target, subject, causeSequence, value, reason);

    public bool IsAlive(EntityId entity) => simulation.Entities.IsAlive(entity);
    public EntityId CreateEntity() => simulation.Entities.Create();
    public void DestroyEntity(EntityId entity) => simulation.DestroyEntity(entity);

    /// <summary>Deferred cross-module change, applied by the receiver at the next settle point.</summary>
    public void Send(ModuleId receiver, in CommandData data) => simulation.Send(receiver, Id, data);

    internal void Seal() => registering = false;
}
