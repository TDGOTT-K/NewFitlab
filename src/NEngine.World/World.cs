using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace NEngine.World;

/// <summary>All partitions plus world-wide state. <see cref="AdvanceTo"/> advances every partition to the same
/// time, then delivers cross-partition mail in a fixed order, so results do not depend on which partition ran
/// first (partitions may later run in parallel without changing results).</summary>
public sealed class World
{
    private readonly SortedDictionary<PartitionId, Partition> partitions = new();
    private readonly HashSet<PartyId> directors = [];
    private long nextGlobal = 1, nextMail;

    public Affiliation Affiliation { get; } = new();
    public long TimeUs { get; private set; }
    public IReadOnlyCollection<Partition> Partitions => partitions.Values;
    public Partition this[PartitionId id] => partitions[id];

    public Partition Add(PartitionId id, IPartitionSimulation simulation, IPartitionRules rules,
        IVisibility? visibility = null, ISupplyPolicy? supply = null)
    {
        if (simulation.TimeUs != TimeUs) throw new ArgumentException("partition clock differs from world clock");
        var partition = new Partition(this, id, simulation, rules, visibility, supply);
        partitions.Add(id, partition);
        return partition;
    }

    /// <summary>A director (scenario, referee) may command anything.</summary>
    public void AddDirector(PartyId party) => directors.Add(party);
    internal bool IsDirector(PartyId party) => directors.Contains(party);

    /// <summary>Not thread-safe: allocate ids from the single world thread or from setup.</summary>
    public GlobalId NewGlobalId() => new(nextGlobal++);

    public void AdvanceTo(long timeUs)
    {
        if (timeUs < TimeUs) throw new ArgumentOutOfRangeException(nameof(timeUs));
        foreach (var p in partitions.Values) p.AdvanceTo(timeUs);
        var outgoing = partitions.Values.SelectMany(p => p.Outbox.Select((m, i) => (Mail: m, Order: i))).ToList();
        foreach (var p in partitions.Values) p.Outbox.Clear();
        foreach (var (mail, _) in outgoing.OrderBy(o => o.Mail.From).ThenBy(o => o.Order))
        {
            if (!partitions.TryGetValue(mail.To, out var to))
                throw new InvalidOperationException($"mail to unknown partition {mail.To.Value}");
            to.Deliver(mail with { Sequence = nextMail++ });
        }
        TimeUs = timeUs;
    }

    public WorldSnapshot Capture() => new(TimeUs, nextGlobal, nextMail,
        partitions.ToDictionary(kv => kv.Key, kv => kv.Value.Capture()),
        Affiliation.Pairs().ToList(), Affiliation.Default, CaptureDirectors());

    private PartyId[] CaptureDirectors()
    {
        // A checkpoint owns its permissions, independent of later grants and restores.
        var captured = new PartyId[directors.Count];
        directors.CopyTo(captured);
        Array.Sort(captured);
        return captured;
    }

    private void RestoreDirectors(PartyId[] captured)
    {
        // Replace authority rather than merging it with grants made after capture.
        directors.Clear();
        foreach (var party in captured) directors.Add(party);
    }

    private void HashDirectors(CanonicalWriter writer)
    {
        // Frame the set and order by PartyId, never by HashSet insertion order.
        var ordered = CaptureDirectors();
        writer.Int(ordered.Length);
        foreach (var party in ordered) writer.Int(party.Value);
    }

    public void Restore(WorldSnapshot s)
    {
        if (!s.Partitions.Keys.Order().SequenceEqual(partitions.Keys))
            throw new ArgumentException("snapshot is for a different set of partitions");
        foreach (var (id, p) in partitions) p.Restore(s.Partitions[id]);
        TimeUs = s.TimeUs;
        nextGlobal = s.NextGlobal;
        nextMail = s.NextMail;
        RestoreDirectors(s.Directors);
        Affiliation.Default = s.DefaultStance;
        Affiliation.Clear();
        foreach (var (a, b, stance) in s.Stances) Affiliation.Set(a, b, stance);
    }

    /// <summary>Canonical hash of the whole world, kernel state included. Equal hashes mean equal futures.</summary>
    public string StateHash()
    {
        using var w = new CanonicalWriter();
        w.Int(4); // world hash format: every variable-length collection has a count prefix
        w.Long(TimeUs); w.Long(nextGlobal); w.Long(nextMail); w.Int((int)Affiliation.Default);
        HashDirectors(w);
        w.Int(Affiliation.Pairs().Count());
        foreach (var (a, b, s) in Affiliation.Pairs())
        {
            w.Int(a.Value);
            w.Int(b.Value);
            w.Int((int)s);
        }
        w.Int(partitions.Count);
        foreach (var p in partitions.Values) p.Hash(w);
        return w.Digest();
    }
}

/// <summary>In-memory checkpoint; restores only into the same world setup. Not a save-file format.</summary>
public sealed class WorldSnapshot
{
    internal WorldSnapshot(long timeUs, long nextGlobal, long nextMail,
        Dictionary<PartitionId, PartitionSnapshot> partitions, List<(PartyId, PartyId, Stance)> stances,
        Stance defaultStance, PartyId[] directors)
    {
        TimeUs = timeUs; NextGlobal = nextGlobal; NextMail = nextMail; Partitions = partitions;
        Stances = stances; DefaultStance = defaultStance;
        Directors = directors;
    }

    public long TimeUs { get; }
    internal long NextGlobal { get; }
    internal long NextMail { get; }
    internal Dictionary<PartitionId, PartitionSnapshot> Partitions { get; }
    internal List<(PartyId, PartyId, Stance)> Stances { get; }
    internal Stance DefaultStance { get; }
    internal PartyId[] Directors { get; }
}

internal sealed class CanonicalWriter : IDisposable
{
    private readonly MemoryStream stream = new();
    private readonly BinaryWriter writer;

    public CanonicalWriter() => writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);

    public void Int(int v) => writer.Write(v);
    public void Long(long v) => writer.Write(v);
    public void Double(double v) => writer.Write(BitConverter.DoubleToInt64Bits(v));
    public void Text(string v) => writer.Write(v);

    public string Digest()
    {
        writer.Flush();
        return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
    }

    public void Dispose()
    {
        writer.Dispose();
        stream.Dispose();
    }
}
