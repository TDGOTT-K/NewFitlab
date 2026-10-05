using System;
using System.Collections.Generic;

namespace NEngine.Kernel.Runtime;

internal interface IBoundaryBuffer
{
    bool IsEmpty { get; }
    void Clear();
}

/// <summary>
/// Owned, bounded workspace for one boundary. Register during Initialize; consume and Clear before the
/// boundary completes. The kernel clears it on Restore, including after a failed advance. Persistent state
/// belongs in tables. Only the registered owner receives this writable object; do not publish it.
/// </summary>
public sealed class BoundaryBuffer<T> : IBoundaryBuffer where T : unmanaged
{
    private readonly T[] items;

    internal BoundaryBuffer(int capacity) => items = new T[capacity];
    public int Count { get; private set; }
    public int Capacity => items.Length;
    public ReadOnlySpan<T> Items => items.AsSpan(0, Count);
    public ref readonly T this[int index] => ref Items[index];
    bool IBoundaryBuffer.IsEmpty => Count == 0;

    public void Add(in T item)
    {
        if (Count == Capacity) throw new KernelFaultException(KernelFault.Capacity);
        items[Count++] = item;
    }

    public void Sort(IComparer<T> comparer) => ItemsToSort(0, Count).Sort(comparer);
    public void Sort(int start, int length, IComparer<T> comparer) => ItemsToSort(start, length).Sort(comparer);
    private Span<T> ItemsToSort(int start, int length) => items.AsSpan(0, Count).Slice(start, length);

    // Unmanaged values retain no objects. Clearing the valid prefix is sufficient.
    public void Clear() => Count = 0;
}
