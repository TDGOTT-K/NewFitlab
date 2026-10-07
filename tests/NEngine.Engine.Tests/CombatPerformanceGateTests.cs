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

    private static CombatBenchmarkResult Result(double[] times, long[] allocations, bool workload = true) =>
        new(times, allocations, "hash", workload, 1, 1, 1, 1, 1);
}
