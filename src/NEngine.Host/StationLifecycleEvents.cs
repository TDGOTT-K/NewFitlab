using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Station;
using NEngine.World;

namespace NEngine.Host;

/// <summary>C9 whole-ship service fact. IDs are authoritative World identities; Seq is the journal sequence.</summary>
public abstract record StationLifecycleEvent(long Seq, long TimeUs, GlobalId SourceId, GlobalId TargetId)
{
    public abstract string Kind { get; }
    public string? Module => null;
}

public sealed record StationDocked(long Seq, long TimeUs, GlobalId SourceId, GlobalId TargetId)
    : StationLifecycleEvent(Seq, TimeUs, SourceId, TargetId)
{
    public override string Kind => "docked";
}

public sealed record StationUndocked(long Seq, long TimeUs, GlobalId SourceId, GlobalId TargetId)
    : StationLifecycleEvent(Seq, TimeUs, SourceId, TargetId)
{
    public override string Kind => "undocked";
}

/// <summary>Quantity is the completed transfer, not the request, inventory total or a snapshot delta.</summary>
public sealed record StationResupplied(long Seq, long TimeUs, GlobalId SourceId, GlobalId TargetId,
    int ChargeTypeId, long Quantity) : StationLifecycleEvent(Seq, TimeUs, SourceId, TargetId)
{
    public override string Kind => "resupplied";
}

/// <summary>Both projections of one drain. Generic accepted/rejected and other raw facts remain available.</summary>
public sealed record StationEventBatch(DomainEvent[] Events, IReadOnlyList<StationLifecycleEvent> Lifecycle);

internal static class StationLifecycleEvents
{
    internal static IReadOnlyList<StationLifecycleEvent> Project(DomainEvent[] events, Partition partition,
        GlobalId station, CombatDefinition definition)
    {
        var result = new List<StationLifecycleEvent>();
        foreach (var item in events)
        {
            if (item.Module != StationFactory.Module) continue;
            var kind = (EveEvent)item.Code;
            if (kind is not (EveEvent.StationDocked or EveEvent.StationUndocked or EveEvent.StationResupplied))
                continue;
            var ship = partition.Global(item.Source);
            StationLifecycleEvent fact = kind switch
            {
                EveEvent.StationDocked => new StationDocked(item.Sequence, item.TimeUs, ship, station),
                EveEvent.StationUndocked => new StationUndocked(item.Sequence, item.TimeUs, ship, station),
                _ => new StationResupplied(item.Sequence, item.TimeUs, ship, station,
                    definition.Ships[definition.ShipOrdinal(item.Source)].Station!.ChargeTypeId,
                    checked((long)item.Value)),
            };
            result.Add(fact);
        }
        return result;
    }
}
