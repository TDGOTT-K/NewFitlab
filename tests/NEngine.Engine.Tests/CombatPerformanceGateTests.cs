using NEngine.Host;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatPerformanceGateTests
{
    [Fact]
    public void One_slow_tick_fails_even_when_p99_is_fast()
    {
        var samples = new double[600];
        Array.Fill(samples, 1);
        samples[317] = 1000.001;
        var result = Result(samples, new long[600]);
        Assert.Equal(1, result.P99);
        Assert.Equal(1000.001, result.Maximum);
        Assert.False(result.Passed);
    }

    [Fact]
    public void Limit_is_inclusive_but_any_tick_allocation_or_invalid_workload_fails()
    {
        Assert.True(Result([1, 1000], [0, 0]).Passed);
        Assert.False(Result([1, 1000], [0, 1]).Passed);
        Assert.False(Result([1, 2], [0, 0], false).Passed);
    }

    [Fact]
    public void Statistics_use_nearest_rank_and_growth_is_normalized_by_fleet_size()
    {
        var result = new CombatBenchmarkResult([4, 1, 3, 2], [0, 0, 0, 0], "hash", true,
            1, 1, 1, 1, 20, [3, 8, 4, 5]);
        Assert.Equal(2.5, result.Mean);
        Assert.Equal(2, result.P50);
        Assert.Equal(4, result.P99);
        Assert.Equal(5, result.EventsPerTick);
        Assert.Equal(8, result.MaximumEvents);
        Assert.Equal(1, CombatBenchmarkResult.GrowthRatio(2, 25, 4, 50));
        Assert.Equal(2, CombatBenchmarkResult.GrowthRatio(2, 25, 8, 50));
    }

    [Fact]
    public void Soak_queue_growth_fails_and_time_growth_is_reported()
    {
        var windows = new CombatBenchmarkWindow[]
        {
            new(1, 300, 1, 7, 8, 2, 20), new(301, 600, 3, 7, 9, 2, 20),
        };
        var result = new CombatBenchmarkResult([1, 3], [0, 0], "hash", true, 1, 1, 1, 1, 1, windows: windows);
        Assert.True(result.TimeDrift);
        Assert.True(result.QueueGrowth);
        Assert.False(result.Passed);
    }

    private static CombatBenchmarkResult Result(double[] times, long[] allocations, bool workload = true) =>
        new(times, allocations, "hash", workload, 1, 1, 1, 1, 1);
}
