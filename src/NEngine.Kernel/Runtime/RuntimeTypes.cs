using System;

namespace NEngine.Kernel.Runtime;

public readonly record struct EntityId(int Index, int Generation)
{
    public static EntityId None => new(-1, 0);
}
public readonly record struct ModuleId(int Value);
public readonly record struct PhaseId(int Value);
public readonly record struct TimerHandle(int Slot, long Generation);
public enum PhaseCommit : byte { AfterPhase, AfterEvent }
public enum CommandOrder : byte { SourceThenProducer, Emission }
public readonly record struct PhasePolicy(PhaseCommit Commit, CommandOrder Commands);

public enum KernelFault : byte
{
    Capacity,
    TimeOrder,
    BoundaryBudget,
    SnapshotMismatch,
    Registration,
    EventCausality,
}

/// <summary>A broken compiled contract or exhausted deterministic resource budget; never swallowed.</summary>
public sealed class KernelFaultException(KernelFault fault) : Exception(fault.ToString())
{
    public KernelFault Fault { get; } = fault;
}

public readonly record struct EventSeed(
    long TimeUs, PhaseId Phase, long OrderKey, ModuleId Module, int Code, EntityId Entity, long Token, double Value);

public readonly record struct ScheduledEvent(EventSeed Data, long Sequence);

/// <summary>
/// Fixed, copyable command payload. Value is the primary scalar; A..D carry an optional four-component vector
/// (for example damage types). Receivers define the meaning per Code and wrap it in typed helpers, so the
/// kernel never boxes or allocates per command.
/// </summary>
public readonly record struct CommandData(EntityId Source, EntityId Target, EntityId Subject, int Code, long Token,
    double Value, double A = 0, double B = 0, double C = 0, double D = 0);

public readonly record struct DeferredCommand(ModuleId Receiver, ModuleId Producer, CommandData Data, long Sequence);

/// <summary>Stable module ids and phase ordinals are assigned by the admitted ruleset, not discovery order.</summary>
public interface IModuleFactory
{
    ModuleId Id { get; }
    ISimulationModule Create();
}

public interface ISimulationModule
{
    void Initialize(ModuleContext context);
    void Bind(ModuleContext context);
    void Handle(in ScheduledEvent item, ModuleContext context);
    void Apply(in DeferredCommand command, ModuleContext context);
    void Settle(ModuleContext context);
}

/// <summary>
/// Optional transient workspace, empty at every completed boundary. Restore calls this even after a failed
/// advance. Implementations only clear scratch; all persistent game state belongs in registered tables.
/// </summary>
public interface IBoundaryScratch
{
    void ResetBoundaryScratch();
}

/// <summary>Constructed only by Admission. Arrays are transferred once; no runtime revalidation or copies.</summary>
public sealed class AdmittedSimulation
{
    internal AdmittedSimulation(int entities, int initialEntities, int phaseCount, int maxEvents, int boundaryBudget,
        IModuleFactory[] modules, EventSeed[] seeds, PhasePolicy[]? phases = null, int maxBufferedEvents = 4096)
    {
        EntityCapacity = entities;
        InitialEntities = initialEntities;
        PhaseCount = phaseCount;
        MaxEvents = maxEvents;
        BoundaryBudget = boundaryBudget;
        Modules = modules;
        Seeds = seeds;
        Phases = phases ?? new PhasePolicy[phaseCount];
        MaxBufferedEvents = maxBufferedEvents;
    }

    public int EntityCapacity { get; }
    public int InitialEntities { get; }
    public int PhaseCount { get; }
    public int MaxEvents { get; }
    public int BoundaryBudget { get; }
    public int MaxBufferedEvents { get; }
    internal IModuleFactory[] Modules { get; }
    internal EventSeed[] Seeds { get; }
    internal PhasePolicy[] Phases { get; }
}
