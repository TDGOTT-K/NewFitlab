using System;
using NEngine.Kernel.Collections;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Runtime;

internal sealed class EntityRegistry
{
    private readonly int[] generations;
    private readonly bool[] alive;
    private readonly MinHeap free;

    public EntityRegistry(int capacity, int initial)
    {
        generations = new int[capacity];
        alive = new bool[capacity];
        free = new MinHeap(capacity);
        for (var i = 0; i < capacity; i++)
            if (i < initial) alive[i] = true;
            else free.Push(i);
    }

    public bool IsAlive(EntityId entity) => entity.Index >= 0 && entity.Index < alive.Length
        && alive[entity.Index] && generations[entity.Index] == entity.Generation;

    public EntityId Create()
    {
        if (free.Count == 0) throw new KernelFaultException(KernelFault.Capacity);
        var index = free.Pop();
        alive[index] = true;
        return new EntityId(index, generations[index]);
    }

    public void Destroy(EntityId entity)
    {
        Invariant.Check(IsAlive(entity), "only a live entity can be destroyed");
        if (generations[entity.Index] == int.MaxValue) throw new KernelFaultException(KernelFault.Capacity);
        alive[entity.Index] = false;
        generations[entity.Index]++;
        free.Push(entity.Index);
    }

    public EntitySnapshot Capture() => new((int[])generations.Clone(), (bool[])alive.Clone());
    public void Restore(EntitySnapshot snapshot)
    {
        Array.Copy(snapshot.Generations, generations, generations.Length);
        Array.Copy(snapshot.Alive, alive, alive.Length);
        while (free.Count > 0) free.Pop();
        for (var i = 0; i < alive.Length; i++) if (!alive[i]) free.Push(i);
    }

    public void WriteState(StateWriter writer)
    {
        writer.Int32(alive.Length);
        for (var i = 0; i < alive.Length; i++)
        {
            writer.Int32(generations[i]);
            writer.Int32(alive[i] ? 1 : 0);
        }
    }
}

internal sealed record EntitySnapshot(int[] Generations, bool[] Alive);
