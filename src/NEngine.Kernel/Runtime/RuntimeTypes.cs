using System;

namespace NEngine.Kernel.Runtime;

public readonly record struct EntityId(int Index, int Generation)
{
    public static EntityId None => new(-1, 0);
}
public readonly record struct ModuleId(int Value);
public readonly record struct PhaseId(int Value);

public enum KernelFault : byte
{
    Capacity,
    TimeOrder,
    BoundaryBudget,
    SnapshotMismatch,
    Registration,
}

/// <summary>A broken compiled contract or exhausted deterministic resource budget; never swallowed.</summary>
public sealed class KernelFaultException(KernelFault fault) : Exception(fault.ToString())
{
    public KernelFault Fault { get; } = fault;
}

public readonly record struct EventSeed(
    long TimeUs, PhaseId Phase, long OrderKey, ModuleId Module, int Code, EntityId Entity, long Token, double Value);

public readonly record struct ScheduledEvent(EventSeed Data, long Sequence);

public readonly record struct DeferredCommand(
    ModuleId Receiver, ModuleId Producer, EntityId Source, EntityId Target, int Code,
    long Token, double Value, long Sequence);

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

/// <summary>Constructed only by Admission. Arrays are transferred once; no runtime revalidation or copies.</summary>
public sealed class AdmittedSimulation
{
    internal AdmittedSimulation(int entities, int initialEntities, int phaseCount, int maxEvents, int boundaryBudget,
        IModuleFactory[] modules, EventSeed[] seeds)
    {
        EntityCapacity = entities;
        InitialEntities = initialEntities;
        PhaseCount = phaseCount;
        MaxEvents = maxEvents;
        BoundaryBudget = boundaryBudget;
        Modules = modules;
        Seeds = seeds;
    }

    public int EntityCapacity { get; }
    public int InitialEntities { get; }
    public int PhaseCount { get; }
    public int MaxEvents { get; }
    public int BoundaryBudget { get; }
    internal IModuleFactory[] Modules { get; }
    internal EventSeed[] Seeds { get; }
}
