using System;
using NEngine.Kernel.Collections;

namespace NEngine.Kernel.Runtime;

/// <summary>Indexed binary heap. Cancel removes work immediately, rather than retaining tombstones until due.</summary>
internal sealed class EventQueue
{
    private readonly ScheduledEvent[] entries;
    private readonly int[] heap;
    private readonly int[] positions;
    private readonly long[] generations;
    private readonly MinHeap free;

    public EventQueue(int capacity)
    {
        entries = new ScheduledEvent[capacity];
        heap = new int[capacity];
        positions = new int[capacity];
        Array.Fill(positions, -1);
        generations = new long[capacity];
        free = new MinHeap(capacity);
        for (var i = 0; i < capacity; i++) free.Push(i);
    }

    public int Count { get; private set; }
    public int Available => entries.Length - Count;
    public long NextSequence { get; private set; }
    public ScheduledEvent Peek() => entries[heap[0]];

    public TimerHandle Push(EventSeed seed)
    {
        if (free.Count == 0 || NextSequence == long.MaxValue) throw new KernelFaultException(KernelFault.Capacity);
        var slot = free.Pop();
        generations[slot] = checked(generations[slot] + 1);
        entries[slot] = new(seed, NextSequence++);
        Up(Count++, slot);
        return new(slot, generations[slot]);
    }

    public bool IsPending(TimerHandle handle) => handle.Slot >= 0 && handle.Slot < entries.Length
        && handle.Generation != 0 && generations[handle.Slot] == handle.Generation && positions[handle.Slot] >= 0;

    public bool Cancel(TimerHandle handle)
    {
        if (!IsPending(handle)) return false;
        Remove(positions[handle.Slot]);
        return true;
    }

    public ScheduledEvent Pop()
    {
        var result = Peek();
        Remove(0);
        return result;
    }

    private void Remove(int index)
    {
        var slot = heap[index];
        positions[slot] = -1;
        free.Push(slot);
        Count--;
        if (index == Count) return;
        var tail = heap[Count];
        if (index > 0 && Compare(entries[tail], entries[heap[(index - 1) / 2]]) < 0) Up(index, tail);
        else Down(index, tail);
    }

    private void Put(int index, int slot) { heap[index] = slot; positions[slot] = index; }

    private void Up(int index, int slot)
    {
        while (index > 0)
        {
            var parent = (index - 1) / 2;
            if (Compare(entries[heap[parent]], entries[slot]) <= 0) break;
            Put(index, heap[parent]);
            index = parent;
        }
        Put(index, slot);
    }

    private void Down(int index, int slot)
    {
        while (index * 2 + 1 < Count)
        {
            var child = index * 2 + 1;
            if (child + 1 < Count && Compare(entries[heap[child + 1]], entries[heap[child]]) < 0) child++;
            if (Compare(entries[slot], entries[heap[child]]) <= 0) break;
            Put(index, heap[child]);
            index = child;
        }
        Put(index, slot);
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
        var items = new ScheduledEvent[Count];
        var slots = new int[Count];
        for (var i = 0; i < Count; i++) { slots[i] = heap[i]; items[i] = entries[heap[i]]; }
        return new(items, slots, (long[])generations.Clone(), NextSequence);
    }

    public void Restore(QueueSnapshot snapshot)
    {
        Count = snapshot.Items.Length;
        NextSequence = snapshot.NextSequence;
        Array.Copy(snapshot.Generations, generations, generations.Length);
        Array.Fill(positions, -1);
        for (var i = 0; i < Count; i++)
        {
            entries[snapshot.Slots[i]] = snapshot.Items[i];
            Put(i, snapshot.Slots[i]);
        }
        while (free.Count > 0) free.Pop();
        for (var i = 0; i < positions.Length; i++) if (positions[i] < 0) free.Push(i);
    }

    public void WriteState(StateWriter writer)
    {
        // Slot identity/allocator generations affect future cancellation; heap layout does not.
        writer.Int64(NextSequence);
        writer.Int32(entries.Length);
        for (var slot = 0; slot < entries.Length; slot++)
        {
            writer.Int64(generations[slot]);
            writer.Int32(positions[slot] >= 0 ? 1 : 0);
            if (positions[slot] < 0) continue;
            var item = entries[slot];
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

internal sealed record QueueSnapshot(ScheduledEvent[] Items, int[] Slots, long[] Generations, long NextSequence);
