using System.Diagnostics;

namespace NEngine.Core;

/// <summary>Opt-in synchronous diagnostics. Inclusive spans; never part of battle state.</summary>
public static class PerformanceProbe
{
    private static readonly string? DirectoryPath = Environment.GetEnvironmentVariable("NENGINE_PROFILE_DIRECTORY");
    private static readonly Dictionary<string, Sample> Samples = new(StringComparer.Ordinal);
    private sealed record Sample(long Count, double Milliseconds, long AllocatedBytes);

    public static IDisposable? Measure(string stage) => string.IsNullOrEmpty(DirectoryPath) ? null : new Span(stage);

    private sealed class Span(string stage) : IDisposable
    {
        private readonly long start = Stopwatch.GetTimestamp();
        private readonly long allocated = GC.GetAllocatedBytesForCurrentThread();
        private readonly int thread = Environment.CurrentManagedThreadId;
        private bool disposed;
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (thread != Environment.CurrentManagedThreadId)
                throw new InvalidOperationException("Performance spans must remain synchronous on one thread.");
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            lock (Samples)
            {
                var previous = Samples.GetValueOrDefault(stage) ?? new Sample(0, 0, 0);
                Samples[stage] = new(previous.Count + 1, previous.Milliseconds + elapsed, previous.AllocatedBytes + bytes);
            }
        }
    }

    public static void Flush(string role)
    {
        if (string.IsNullOrEmpty(DirectoryPath)) return;
        Directory.CreateDirectory(DirectoryPath);
        lock (Samples)
        {
            var path = Path.Combine(DirectoryPath, $"{role}-{Environment.ProcessId}-{Guid.NewGuid():N}.json");
            Wire.Write(path, new { role, processId = Environment.ProcessId,
                scope = "inclusive_synchronous_thread_allocations_not_peak_memory_or_cpu_time",
                runtime = Environment.Version.ToString(), stages = Samples.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value) });
        }
    }
}
