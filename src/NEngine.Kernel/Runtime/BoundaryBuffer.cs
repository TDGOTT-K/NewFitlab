using System;

namespace NEngine.Kernel.Runtime;

/// <summary>
/// Kernel-owned scratch that lives inside one boundary only: a module appends to it while the boundary runs and
/// drains it before the boundary settles. Because it is empty at every boundary, it is not world state: it never
/// enters snapshots or hashes. The kernel enforces that contract instead of trusting each module: a buffer left
/// non-empty when a boundary closes is a <see cref="KernelFault.BoundaryScratch"/>, and
/// <see cref="Simulation.Restore"/>
/// empties every buffer, so an exception that aborted a boundary can never leak into the restored run.
/// Modules must not keep any other mutable fields (architecture test).
/// </summary>
public sealed class BoundaryBuffer<T> where T : unmanaged
{
    private readonly T[] items;

    internal BoundaryBuffer(int capacity) => items = new T[Math.Max(1, capacity)];

    public int Count { get; private set; }
    public bool IsEmpty => Count == 0;

    /// <summary>Items in append order. Valid until the next <see cref="Add"/> or <see cref="Clear"/>.</summary>
    public Span<T> Items => items.AsSpan(0, Count);

    public void Add(in T item)
    {
        if (Count == items.Length) throw new KernelFaultException(KernelFault.Capacity);
        items[Count++] = item;
    }

    public void Clear() => Count = 0;
}

internal interface IBoundaryScratch
{
    bool IsEmpty { get; }
    void Clear();
}

internal sealed class BoundaryScratch<T>(BoundaryBuffer<T> buffer) : IBoundaryScratch where T : unmanaged
{
    public bool IsEmpty => buffer.IsEmpty;
    public void Clear() => buffer.Clear();
}
