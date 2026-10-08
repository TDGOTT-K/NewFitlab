namespace NEngine.Host;

/// <summary>Every sample participates in the gate; nearest-rank percentiles describe the distribution.</summary>
public sealed class CombatBenchmarkResult
{
    public CombatBenchmarkResult(double[] times, long[] allocations, string hash, bool workload,
        long hits, long reloads, double damage, double repaired, long processedEvents,
        long[]? events = null, CombatBenchmarkWindow[]? windows = null)
    {
        Mean = times.Average();
        Array.Sort(times);
        Maximum = times[^1];
        P50 = times[(int)Math.Ceiling(times.Length * 0.5) - 1];
        P99 = times[(int)Math.Ceiling(times.Length * 0.99) - 1];
        Allocated = allocations.Sum();
        MaximumAllocated = allocations.Max();
        Hash = hash; Workload = workload; Hits = hits; Reloads = reloads;
        Damage = damage; Repaired = repaired; ProcessedEvents = processedEvents;
        EventsPerTick = (double)processedEvents / times.Length;
        MaximumEvents = events?.Max() ?? 0;
        Windows = windows ?? [];
    }

    public double Maximum { get; }
    public double P50 { get; }
    public double P99 { get; }
    public double Mean { get; }
    public long Allocated { get; }
    public long MaximumAllocated { get; }
    public string Hash { get; }
    public bool Workload { get; }
    public long Hits { get; }
    public long Reloads { get; }
    public double Damage { get; }
    public double Repaired { get; }
    public long ProcessedEvents { get; }
    public double EventsPerTick { get; }
    public long MaximumEvents { get; }
    public CombatBenchmarkWindow[] Windows { get; }
    public bool TimeDrift => Windows.Length > 1 && Windows[^1].Mean > 2 * Windows[0].Mean;
    public bool QueueGrowth => Windows.Length > 1 && Windows[^1].QueueMax > Windows[0].QueueMax;
    public bool Passed => Maximum <= CombatBenchmark.MaximumMilliseconds && MaximumAllocated == 0
        && Workload && !QueueGrowth;

    /// <summary>Ratio of cost per ship; a linear increase has ratio one.</summary>
    public static double GrowthRatio(double previousMs, int previousShips, double currentMs, int currentShips) =>
        (currentMs / currentShips) / (previousMs / previousShips);
}

public sealed record CombatBenchmarkWindow(int Start, int End, double Mean, int QueueMin, int QueueMax,
    int Tables, int Rows)
{
    internal static CombatBenchmarkWindow[] Build(double[] times, int[] queue, int tables, int rows)
    {
        const int block = 300;
        var result = new CombatBenchmarkWindow[(times.Length + block - 1) / block];
        for (var i = 0; i < result.Length; i++)
        {
            var start = i * block;
            var end = Math.Min(start + block, times.Length);
            var sum = 0.0;
            var min = int.MaxValue;
            var max = 0;
            for (var j = start; j < end; j++)
            {
                sum += times[j];
                min = Math.Min(min, queue[j]);
                max = Math.Max(max, queue[j]);
            }
            result[i] = new(start + 1, end, sum / (end - start), min, max, tables, rows);
        }
        return result;
    }
}
