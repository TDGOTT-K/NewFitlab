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
    private readonly Comparison<T> comparison;
    private IComparer<T> sortingComparer = null!;

    internal BoundaryBuffer(int capacity)
    {
        items = new T[capacity];
        comparison = Compare;
    }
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

    public void Sort(IComparer<T> comparer) => Sort(0, Count, comparer);
    public void Sort(int start, int length, IComparer<T> comparer)
    {
        sortingComparer = comparer;
        // Span.Sort(IComparer<T>) creates a comparison delegate on every call. Cache that adapter once,
        // retaining the same sorting algorithm and comparer ordering for full buffers and target slices.
        ItemsToSort(start, length).Sort(comparison);
    }
    private int Compare(T a, T b) => sortingComparer.Compare(a, b);
    private Span<T> ItemsToSort(int start, int length) => items.AsSpan(0, Count).Slice(start, length);

    // Unmanaged values retain no objects. Clearing the valid prefix is sufficient.
    public void Clear() => Count = 0;
}
