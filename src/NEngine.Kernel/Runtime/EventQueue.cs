using System;

namespace NEngine.Kernel.Runtime;

/// <summary>Binary heap with a total order. Sequence is preserved across internal checkpoints.</summary>
internal sealed class EventQueue(int capacity)
{
    private readonly ScheduledEvent[] entries = new ScheduledEvent[capacity];
    public int Count { get; private set; }
    public long NextSequence { get; private set; }
    public ScheduledEvent Peek() => entries[0];

    public void Push(EventSeed seed)
    {
        if (Count == entries.Length || NextSequence == long.MaxValue)
            throw new KernelFaultException(KernelFault.Capacity);
        var value = new ScheduledEvent(seed, NextSequence++);
        var index = Count++;
        while (index > 0)
        {
            var parent = (index - 1) / 2;
            if (Compare(entries[parent], value) <= 0) break;
            entries[index] = entries[parent];
            index = parent;
        }
        entries[index] = value;
    }

    public ScheduledEvent Pop()
    {
        var result = entries[0];
        var tail = entries[--Count];
        var index = 0;
        while (index * 2 + 1 < Count)
        {
            var child = index * 2 + 1;
            if (child + 1 < Count && Compare(entries[child + 1], entries[child]) < 0) child++;
            if (Compare(tail, entries[child]) <= 0) break;
            entries[index] = entries[child];
            index = child;
        }
        entries[index] = tail;
        return result;
    }

    internal static int Compare(ScheduledEvent a, ScheduledEvent b)
    {
        var order = a.Data.TimeUs.CompareTo(b.Data.TimeUs);
        if (order != 0) return order;
        order = a.Data.Phase.Value.CompareTo(b.Data.Phase.Value);
        if (order != 0) return order;
        order = a.Data.OrderKey.CompareTo(b.Data.OrderKey);
        return order != 0 ? order : a.Sequence.CompareTo(b.Sequence);
    }

    public QueueSnapshot Capture()
    {
        var copy = new ScheduledEvent[Count];
        Array.Copy(entries, copy, Count);
        return new QueueSnapshot(copy, NextSequence);
    }

    public void Restore(QueueSnapshot snapshot)
    {
        Count = snapshot.Items.Length;
        Array.Copy(snapshot.Items, entries, Count);
        NextSequence = snapshot.NextSequence;
    }

    public void WriteState(StateWriter writer)
    {
        // Canonical order, independent of heap layout. Boundary-only diagnostic allocation.
        var copy = Capture().Items;
        Array.Sort(copy, Compare);
        writer.Int64(NextSequence);
        writer.Int32(copy.Length);
        for (var i = 0; i < copy.Length; i++)
        {
            var item = copy[i];
            var data = item.Data;
            writer.Int64(data.TimeUs);
            writer.Int32(data.Phase.Value);
            writer.Int64(data.OrderKey);
            writer.Int64(item.Sequence);
            writer.Int32(data.Module.Value);
            writer.Int32(data.Code);
            writer.Entity(data.Entity);
            writer.Int64(data.Token);
            writer.Double(data.Value);
        }
    }
}

internal sealed record QueueSnapshot(ScheduledEvent[] Items, long NextSequence);
