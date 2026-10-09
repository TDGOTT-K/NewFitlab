namespace NEngine.Host;

// Background GC can add counter noise to allocation-free intervals (dotnet/runtime #134724).
// Callers must serialize these process-wide regions; setup and teardown are outside the measured work.
internal readonly ref struct AllocationMeasurement
{
    private readonly long before;

    public AllocationMeasurement()
    {
        if (!GC.TryStartNoGCRegion(16 * 1024 * 1024))
            throw new InvalidOperationException("Could not start the allocation measurement no-GC region.");
        before = GC.GetAllocatedBytesForCurrentThread();
    }

    internal long AllocatedBytes => GC.GetAllocatedBytesForCurrentThread() - before;

    // EndNoGCRegion also fails if measured work exhausted the region; never accept a noisy sample.
    public void Dispose() => GC.EndNoGCRegion();
}
