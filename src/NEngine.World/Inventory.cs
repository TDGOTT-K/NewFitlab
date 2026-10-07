using System;
using System.Collections.Generic;

namespace NEngine.World;

/// <summary>Item stacks per container (a ship's cargo, a station hangar). Quantities are exact integers;
/// iteration is ordered so saves and hashes are reproducible.</summary>
public sealed class Inventory
{
    private readonly SortedDictionary<GlobalId, SortedDictionary<int, long>> containers = new();

    public long Quantity(GlobalId container, int typeId)
        => containers.TryGetValue(container, out var c) && c.TryGetValue(typeId, out var q) ? q : 0;

    public void Add(GlobalId container, int typeId, long quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        if (quantity == 0) return;
        if (!containers.TryGetValue(container, out var c)) containers[container] = c = new();
        c[typeId] = checked(c.GetValueOrDefault(typeId) + quantity);
    }

    /// <summary>Removes the quantity if all of it is there; otherwise changes nothing and returns false.</summary>
    public bool Take(GlobalId container, int typeId, long quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        if (Quantity(container, typeId) < quantity) return false;
        if (quantity == 0) return true;
        var c = containers[container];
        if ((c[typeId] -= quantity) == 0) c.Remove(typeId);
        if (c.Count == 0) containers.Remove(container);
        return true;
    }

    public IEnumerable<(int TypeId, long Quantity)> Contents(GlobalId container)
    {
        if (!containers.TryGetValue(container, out var c)) yield break;
        foreach (var (type, q) in c) yield return (type, q);
    }

    public IEnumerable<(GlobalId Container, int TypeId, long Quantity)> All()
    {
        foreach (var (container, c) in containers)
            foreach (var (type, q) in c) yield return (container, type, q);
    }

    internal Inventory Copy()
    {
        var copy = new Inventory();
        foreach (var (container, type, q) in All()) copy.Add(container, type, q);
        return copy;
    }
}

/// <summary>Where restocking comes from. The default is unlimited; a scenario or an economy can replace it.</summary>
public interface ISupplyPolicy
{
    /// <summary>How much of the request the station at <paramref name="station"/> can provide now.</summary>
    long Available(PartitionId partition, GlobalId station, int typeId, long requested);
}

public sealed class UnlimitedSupply : ISupplyPolicy
{
    public static readonly UnlimitedSupply Instance = new();
    public long Available(PartitionId partition, GlobalId station, int typeId, long requested) => requested;
}

/// <summary>A timed service (refit, restock, repair) that completes at <see cref="EndUs"/>. Kind and payload
/// mean whatever the ruleset says; the world only orders and times them.</summary>
public sealed record ServiceJob(long Id, int Kind, PartyId Requester, GlobalId Subject, long StartUs, long EndUs,
    long A = 0, long B = 0, double Value = 0);
