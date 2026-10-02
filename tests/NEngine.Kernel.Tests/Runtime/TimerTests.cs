using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Runtime;

public sealed class TimerTests
{
    [Fact]
    public void CancelReleasesCapacityAndOldHandleCannotCancelReplacement()
    {
        var queue = new EventQueue(1);
        var old = queue.Push(Seed(99));
        Assert.False(queue.IsPending(default));
        Assert.True(queue.Cancel(old));
        Assert.False(queue.Cancel(old));
        var replacement = queue.Push(Seed(1));
        Assert.Equal(old.Slot, replacement.Slot);
        Assert.NotEqual(old.Generation, replacement.Generation);
        Assert.False(queue.Cancel(old));
        Assert.True(queue.IsPending(replacement));
        Assert.Equal(1, queue.Pop().Data.TimeUs);
        Assert.False(queue.IsPending(replacement));
    }

    [Fact]
    public void RemovingRootMiddleAndLeafKeepsGlobalOrder()
    {
        var queue = new EventQueue(16);
        var handles = new Dictionary<long, TimerHandle>();
        foreach (var time in new long[] { 7, 2, 11, 1, 9, 4, 6, 3, 10, 5, 8, 12 })
            handles.Add(time, queue.Push(Seed(time)));
        Assert.True(queue.Cancel(handles[1]));
        Assert.True(queue.Cancel(handles[7]));
        Assert.True(queue.Cancel(handles[12]));
        var result = new List<long>();
        while (queue.Count > 0) result.Add(queue.Pop().Data.TimeUs);
        Assert.Equal(new long[] { 2, 3, 4, 5, 6, 8, 9, 10, 11 }, result);
    }

    [Fact]
    public void RepeatedFarFutureCancellationDoesNotAccumulateTombstones()
    {
        var queue = new EventQueue(2);
        var keeper = queue.Push(Seed(10));
        for (var i = 0; i < 64; i++) Assert.True(queue.Cancel(queue.Push(Seed(long.MaxValue - i))));
        Assert.Equal(1, queue.Count);
        Assert.True(queue.IsPending(keeper));
        Assert.Equal(10, queue.Pop().Data.TimeUs);
    }

    [Fact]
    public void SnapshotPreservesLiveHandlesAllocatorAndCancellation()
    {
        var original = new EventQueue(4);
        var cancelled = original.Push(Seed(4));
        var live = original.Push(Seed(2));
        original.Cancel(cancelled);
        var saved = original.Capture();
        var fork = new EventQueue(4);
        fork.Restore(saved);
        Assert.True(fork.IsPending(live));
        Assert.False(fork.IsPending(cancelled));
        Assert.Equal(original.Push(Seed(3)), fork.Push(Seed(3)));
        original.Cancel(live);
        fork.Cancel(live);
        Assert.Equal(Hash(original), Hash(fork));
        Assert.Equal(original.Pop(), fork.Pop());
        fork.Restore(saved);
        Assert.True(fork.IsPending(live));
    }

    [Fact]
    public void AllocatorHistoryAffectsFutureHandlesEvenIfQueueIsEmpty()
    {
        var a = new EventQueue(1);
        var b = new EventQueue(1);
        a.Cancel(a.Push(Seed(1)));
        Assert.NotEqual(Hash(a), Hash(b));
    }

    private static EventSeed Seed(long time) => new(time, new(0), 0, new(0), 0, EntityId.None, 0, 0);
    private static string Hash(EventQueue queue)
    {
        using var writer = new StateWriter();
        queue.WriteState(writer);
        return writer.Finish();
    }
}
