using System;
using System.Collections.Generic;

namespace NEngine.World;

/// <summary>World-wide entity identity. Survives partition moves, saves and replays; kernel EntityIds do not.</summary>
public readonly record struct GlobalId(long Value) : IComparable<GlobalId>
{
    public static readonly GlobalId None = new(0);
    public int CompareTo(GlobalId other) => Value.CompareTo(other.Value);
    public override string ToString() => $"g{Value}";
}

/// <summary>A star system. Each one is simulated independently with a single writer.</summary>
public readonly record struct PartitionId(int Value) : IComparable<PartitionId>
{
    public int CompareTo(PartitionId other) => Value.CompareTo(other.Value);
}

public enum PartyKind : byte { Player, Npc, Script, Director }

/// <summary>Who can own or control things: a player, an NPC faction, a script, or the scenario director.
/// Players, characters and organizations are separate concepts; a party is only the acting side.</summary>
public readonly record struct PartyId(int Value) : IComparable<PartyId>
{
    public static readonly PartyId None = new(0);
    public int CompareTo(PartyId other) => Value.CompareTo(other.Value);
}

public enum ControlSource : byte { None, Manual, Script, Ai }

/// <summary>Owner and current controller are separate: taking over a ship changes the controller only.</summary>
public readonly record struct Control(PartyId Owner, PartyId Controller, ControlSource Source);

public enum Stance : sbyte { Hostile = -1, Neutral = 0, Friendly = 1 }

/// <summary>Pairwise stances between parties. Symmetric; unlisted pairs use the default.</summary>
public sealed class Affiliation
{
    private readonly SortedDictionary<(int, int), Stance> pairs = new();

    public Stance Default { get; set; } = Stance.Neutral;

    public Stance Of(PartyId a, PartyId b)
        => a == b ? Stance.Friendly : pairs.TryGetValue(Key(a, b), out var s) ? s : Default;

    public void Set(PartyId a, PartyId b, Stance stance) => pairs[Key(a, b)] = stance;

    public void Clear() => pairs.Clear();

    public IEnumerable<(PartyId A, PartyId B, Stance Stance)> Pairs()
    {
        foreach (var ((a, b), s) in pairs) yield return (new(a), new(b), s);
    }

    private static (int, int) Key(PartyId a, PartyId b)
        => a.Value <= b.Value ? (a.Value, b.Value) : (b.Value, a.Value);
}
