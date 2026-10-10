using System;
using System.Collections.Generic;
using NEngine.Kernel.Attributes;

namespace NEngine.Kernel.Runtime;

/// <summary>One simulation has one writer thread. Construction tasks can be parallel; phase commits are
/// serial.</summary>
public sealed class Simulation
{
    private readonly ISimulationModule[] modules;
    private readonly ModuleContext[] contexts;
    private readonly EventQueue queue;
    private readonly EventJournal journal;
    private readonly List<DeferredCommand> commands;
    private readonly List<DeferredCommand> applying;
    private readonly bool[] dirty;
    private long nextCommand;
    private int budget;
    private bool atBoundary = true;
    private bool started;
    private bool phaseHasEvent;
    private long lastOrderKey;

    public Simulation(AdmittedSimulation definition)
    {
        Definition = definition;
        // Delayed first commands must not allocate in a tick; admission already bounds each batch.
        commands = new(definition.BoundaryBudget);
        applying = new(definition.BoundaryBudget);
        Entities = new EntityRegistry(definition.EntityCapacity, definition.InitialEntities);
        modules = new ISimulationModule[definition.Modules.Length];
        contexts = new ModuleContext[modules.Length];
        dirty = new bool[modules.Length];
        queue = new EventQueue(definition.MaxEvents);
        journal = new EventJournal(definition.MaxBufferedEvents);
        for (var i = 0; i < modules.Length; i++)
        {
            modules[i] = definition.Modules[i].Create();
            contexts[i] = new ModuleContext(this, new ModuleId(i));
        }
        for (var i = 0; i < modules.Length; i++) modules[i].Initialize(contexts[i]);
        for (var i = 0; i < modules.Length; i++) contexts[i].Seal();
        for (var i = 0; i < modules.Length; i++) modules[i].Bind(contexts[i]);
        for (var i = 0; i < modules.Length; i++) SettleTables(i);
        for (var i = 0; i < definition.Seeds.Length; i++) Schedule(definition.Seeds[i]);
    }

    public AdmittedSimulation Definition { get; }
    public long TimeUs { get; private set; }
    public PhaseId Phase { get; private set; } = new(-1);
    public long ProcessedEvents { get; private set; }

    /// <summary>Boundary diagnostics; total row capacity includes component and attribute tables.</summary>
    public (int PendingEvents, int Tables, int TableRows) Footprint()
    {
        RequireBoundary();
        int tables = 0, rows = 0;
        for (var m = 0; m < contexts.Length; m++)
            for (var t = 0; t < contexts[m].Tables.Count; t++)
            {
                tables++;
                rows += contexts[m].Tables[t].Capacity;
            }
        return (queue.Count, tables, rows);
    }
    internal EntityRegistry Entities { get; }
    internal ModuleContext Context(ModuleId id) => contexts[id.Value];

    public ITableView<T> ReadTable<T>(ModuleId owner, int table) where T : unmanaged =>
        contexts[owner.Value].ReadTable<T>(owner, table);

    public IAttributeView ReadAttributes(ModuleId owner, int table) =>
        contexts[owner.Value].ReadAttributes(owner, table);

    internal TimerHandle Schedule(EventSeed seed)
    {
        if (seed.TimeUs < TimeUs || (seed.TimeUs == TimeUs &&
            ((atBoundary && started) || seed.Phase.Value < Phase.Value)))
            throw new KernelFaultException(KernelFault.TimeOrder);
        if (!atBoundary && seed.TimeUs == TimeUs && seed.Phase == Phase && phaseHasEvent
            && seed.OrderKey < lastOrderKey) throw new KernelFaultException(KernelFault.TimeOrder);
        return queue.Push(seed);
    }

    internal bool CancelTimer(TimerHandle handle) => queue.Cancel(handle);
    internal bool IsTimerPending(TimerHandle handle) => queue.IsPending(handle);

    public bool Enqueue(AdmittedEventBatch batch)
    {
        RequireBoundary();
        if (!ReferenceEquals(batch.Definition, Definition) || batch.SubmittedAtUs != TimeUs)
            throw new KernelFaultException(KernelFault.SnapshotMismatch);
        if (batch.Count > queue.Available || batch.Count > long.MaxValue - queue.NextSequence)
            return false;
        for (var i = 0; i < batch.Count; i++) queue.Push(batch.Events[i]);
        return true;
    }

    internal long Emit(ModuleId module, int code, EntityId source, EntityId target, EntityId subject, long cause,
        double value, int reason) =>
        journal.Emit(TimeUs, Phase, module, code, source, target, subject, cause, value, reason);

    public DomainEvent[] DrainEvents()
    {
        RequireBoundary();
        return journal.Drain();
    }

    internal void Send(ModuleId receiver, ModuleId producer, in CommandData data)
    {
        if (commands.Count >= Definition.BoundaryBudget || nextCommand == long.MaxValue)
            throw new KernelFaultException(KernelFault.BoundaryBudget);
        commands.Add(new(receiver, producer, data, nextCommand++));
    }

    internal void DestroyEntity(EntityId entity)
    {
        Entities.Destroy(entity);
        for (var m = 0; m < contexts.Length; m++)
            for (var t = 0; t < contexts[m].Tables.Count; t++) contexts[m].Tables[t].Clear(entity.Index);
    }

    /// <summary>Stops at a fully settled boundary. Exceptions poison this run; restore or create a new run.</summary>
    public void AdvanceTo(long timeUs)
    {
        if (!atBoundary || timeUs < TimeUs) throw new KernelFaultException(KernelFault.TimeOrder);
        while (queue.Count > 0 && queue.Peek().Data.TimeUs <= timeUs)
        {
            atBoundary = false;
            TimeUs = queue.Peek().Data.TimeUs;
            budget = Definition.BoundaryBudget;
            for (var phase = 0; phase < Definition.PhaseCount; phase++)
            {
                Phase = new PhaseId(phase);
                phaseHasEvent = false;
                do
                {
                    while (queue.Count > 0 && queue.Peek().Data.TimeUs == TimeUs &&
                           queue.Peek().Data.Phase == Phase)
                    {
                        Spend();
                        var item = queue.Pop();
                        lastOrderKey = item.Data.OrderKey;
                        phaseHasEvent = true;
                        if (item.Data.Entity != EntityId.None && !Entities.IsAlive(item.Data.Entity)) continue;
                        var module = item.Data.Module.Value;
                        modules[module].Handle(item, contexts[module]);
                        dirty[module] = true;
                        ProcessedEvents++;
                        if (Definition.Phases[phase].Commit == PhaseCommit.AfterEvent) Settle();
                    }
                    Settle();
                } while (queue.Count > 0 && queue.Peek().Data.TimeUs == TimeUs && queue.Peek().Data.Phase == Phase);
            }
            RequireEmptyWorkspace();
            atBoundary = true;
            started = true;
        }
        TimeUs = timeUs;
        Phase = new PhaseId(-1);
        started = true;
    }

    private void Settle()
    {
        while (true)
        {
            applying.Clear();
            applying.AddRange(commands);
            commands.Clear();
            if (Definition.Phases[Phase.Value].Commands == CommandOrder.SourceThenProducer)
                applying.Sort(CompareCommands);
            for (var i = 0; i < applying.Count; i++)
            {
                Spend();
                var command = applying[i];
                if (command.Data.Target != EntityId.None && !Entities.IsAlive(command.Data.Target)) continue;
                var receiver = command.Receiver.Value;
                modules[receiver].Apply(command, contexts[receiver]);
                dirty[receiver] = true;
            }
            for (var i = 0; i < modules.Length; i++)
            {
                if (!dirty[i]) continue;
                Spend();
                dirty[i] = false;
                SettleTables(i);
                modules[i].Settle(contexts[i]);
                SettleTables(i);
            }
            if (commands.Count == 0) break;
        }
        applying.Clear();
    }

    private static int CompareCommands(DeferredCommand a, DeferredCommand b)
    {
        var order = a.Data.Source.Index.CompareTo(b.Data.Source.Index);
        if (order != 0) return order;
        order = a.Producer.Value.CompareTo(b.Producer.Value);
        return order != 0 ? order : a.Sequence.CompareTo(b.Sequence);
    }

    private void SettleTables(int module)
    {
        var tables = contexts[module].Tables;
        for (var t = 0; t < tables.Count; t++) tables[t].Settle();
    }

    private void Spend()
    {
        if (--budget < 0) throw new KernelFaultException(KernelFault.BoundaryBudget);
    }

    public WorldSnapshot Capture()
    {
        RequireBoundary();
        var tables = new object[contexts.Length][];
        for (var m = 0; m < contexts.Length; m++)
        {
            tables[m] = new object[contexts[m].Tables.Count];
            for (var t = 0; t < tables[m].Length; t++) tables[m][t] = contexts[m].Tables[t].Capture();
        }
        return new(Definition, TimeUs, started, nextCommand, queue.Capture(), Entities.Capture(),
            tables, journal.Capture());
    }

    public void Restore(WorldSnapshot snapshot)
    {
        if (!ReferenceEquals(snapshot.Definition, Definition))
            throw new KernelFaultException(KernelFault.SnapshotMismatch);
        for (var m = 0; m < contexts.Length; m++)
            for (var b = 0; b < contexts[m].BoundaryBuffers.Count; b++) contexts[m].BoundaryBuffers[b].Clear();
        for (var m = 0; m < contexts.Length; m++)
            for (var t = 0; t < contexts[m].Tables.Count; t++) contexts[m].Tables[t].Restore(snapshot.Tables[m][t]);
        queue.Restore(snapshot.Queue);
        Entities.Restore(snapshot.Entities);
        journal.Restore(snapshot.Journal);
        TimeUs = snapshot.TimeUs;
        started = snapshot.Started;
        nextCommand = snapshot.NextCommand;
        commands.Clear();
        applying.Clear();
        Array.Clear(dirty);
        Phase = new PhaseId(-1);
        atBoundary = true;
    }

    public string StateHash()
    {
        RequireBoundary();
        using var writer = new StateWriter();
        writer.Int32(2); // Canonical runtime state format, not an external checkpoint schema.
        writer.Int32(Definition.PhaseCount);
        for (var p = 0; p < Definition.PhaseCount; p++)
        {
            writer.Int32((int)Definition.Phases[p].Commit);
            writer.Int32((int)Definition.Phases[p].Commands);
        }
        writer.Int64(TimeUs);
        writer.Int32(started ? 1 : 0);
        writer.Int64(nextCommand);
        journal.WriteState(writer);
        Entities.WriteState(writer);
        queue.WriteState(writer);
        writer.Int32(contexts.Length);
        for (var m = 0; m < contexts.Length; m++)
        {
            writer.Int32(m);
            writer.Int32(contexts[m].Tables.Count);
            for (var t = 0; t < contexts[m].Tables.Count; t++) contexts[m].Tables[t].WriteState(writer);
        }
        return writer.Finish();
    }

    private void RequireBoundary()
    {
        if (!atBoundary || commands.Count != 0) throw new KernelFaultException(KernelFault.TimeOrder);
        RequireEmptyWorkspace();
    }

    private void RequireEmptyWorkspace()
    {
        for (var m = 0; m < contexts.Length; m++)
            for (var b = 0; b < contexts[m].BoundaryBuffers.Count; b++)
                if (!contexts[m].BoundaryBuffers[b].IsEmpty)
                    throw new KernelFaultException(KernelFault.UnsettledScratch);
    }

    /// <summary>Read API published by a module during Initialize; cold lookup for hosts and adapters.</summary>
    public T Api<T>(ModuleId owner) where T : class => contexts[owner.Value].Published<T>();
}
