using System.Collections.Generic;
using NEngine.Kernel.Runtime;

namespace NEngine.World;

/// <summary>An order from a party about one entity it controls. Code and arguments mean what the ruleset says.
/// Commands are applied at the next tick boundary, ordered by (time, issuer, sequence).</summary>
public sealed record Command(PartyId Issuer, GlobalId Subject, int Code, GlobalId Target = default,
    long A = 0, long B = 0, double Value = 0);

public enum CommandResult : byte { Queued, UnknownSubject, NotController, Invalid }

/// <summary>Moves something to another partition: a ship through a gate, a message, a delayed arrival.
/// Delivered by the world at a tick boundary, never mid-tick. Payload means what the ruleset says.</summary>
public sealed record Mail(PartitionId From, PartitionId To, long Sequence, GlobalId Subject, long ArriveUs,
    int Kind, long A = 0, long B = 0, double Value = 0);

/// <summary>The kernel simulation of one partition, as the world drives it. Host adapts the kernel to this.</summary>
public interface IPartitionSimulation
{
    long TimeUs { get; }
    void AdvanceTo(long timeUs);
    /// <summary>Queues future events; every seed is after <see cref="TimeUs"/>. False when the queue is full.</summary>
    bool Enqueue(IReadOnlyList<EventSeed> seeds);
    object Capture();
    void Restore(object snapshot);
    string StateHash();
}

/// <summary>What a ruleset sees of its partition during a callback.</summary>
public interface IPartitionContext
{
    PartitionId Id { get; }
    long TimeUs { get; }
    IPartitionSimulation Simulation { get; }
    Affiliation Affiliation { get; }
    Inventory Inventory { get; }
    ISupplyPolicy Supply { get; }

    bool TryLocal(GlobalId id, out EntityId local);
    GlobalId Global(EntityId local);
    void Map(GlobalId id, EntityId local);
    void Unmap(GlobalId id);

    Control ControlOf(GlobalId id);
    void SetControl(GlobalId id, Control control);

    long Schedule(int kind, PartyId requester, GlobalId subject, long durationUs, long a = 0, long b = 0,
        double value = 0);
    void Send(PartitionId to, GlobalId subject, long arriveUs, int kind, long a = 0, long b = 0, double value = 0);
    GlobalId NewGlobalId();
}

/// <summary>The ruleset side of a partition. All game meaning lives here; the world only orders, checks
/// control and moves things between partitions.</summary>
public interface IPartitionRules
{
    /// <summary>Kernel events for an accepted command, or null if the ruleset rejects it now.</summary>
    IReadOnlyList<EventSeed>? Translate(IPartitionContext context, Command command);

    /// <summary>What <paramref name="observer"/> is shown of the given visible entities.</summary>
    object Observe(IPartitionContext context, PartyId observer, IReadOnlyList<GlobalId> visible);

    void Complete(IPartitionContext context, ServiceJob job);

    void Receive(IPartitionContext context, Mail mail);
}

/// <summary>Which entities a party may see. Controlled and owned entities are always visible.</summary>
public interface IVisibility
{
    IEnumerable<GlobalId> Visible(IPartitionContext context, PartyId observer);
}

/// <summary>Everyone sees everything in the partition (no fog of war).</summary>
public sealed class AllVisible : IVisibility
{
    public static readonly AllVisible Instance = new();
    public IEnumerable<GlobalId> Visible(IPartitionContext context, PartyId observer)
        => ((Partition)context).Mapped;
}
