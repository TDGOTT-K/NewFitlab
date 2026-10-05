namespace NEngine.Kernel.Collections;

/// <summary>Binary min-heap of non-negative ints with fixed capacity. Allocation-free after construction.</summary>
internal sealed class MinHeap(int capacity)
{
    private readonly int[] items = new int[Math.Max(capacity, 1)];

    public int Count { get; private set; }

    public void Push(int value)
    {
        var i = Count++;
        items[i] = value;
        while (i > 0)
        {
            var parent = (i - 1) >> 1;
            if (items[parent] <= value) break;
            items[i] = items[parent];
            i = parent;
        }
        items[i] = value;
    }

    public int Pop()
    {
        var top = items[0];
        var last = items[--Count];
        var i = 0;
        while (true)
        {
            var child = 2 * i + 1;
            if (child >= Count) break;
            if (child + 1 < Count && items[child + 1] < items[child]) child++;
            if (items[child] >= last) break;
            items[i] = items[child];
            i = child;
        }
        items[i] = last;
        return top;
    }
}
