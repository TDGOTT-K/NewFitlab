using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ScenarioTickSummaryTests
{
    [Fact]
    public void Differing_metric_ranks_keep_original_pairs_after_summaries()
    {
        List<double> wall = [30, 10, 20], script = [1, 3, 2];
        List<long> bytes = [200, 300, 100];
        using var output = new StringWriter();
        ScenarioTickSummary.Write(output, "synthetic", "wall", wall, "ms", "F6");
        ScenarioTickSummary.Write(output, "synthetic", "script", script, "ms", "F6");
        ScenarioTickSummary.Write(output, "synthetic", "alloc", bytes, "bytes", "0");
        Assert.Equal(new[] { 30.0, 10, 20 }, wall);
        Assert.Equal(new[] { 1.0, 3, 2 }, script);
        Assert.Equal(new long[] { 200, 300, 100 }, bytes);
        Assert.Contains("median_ms=20.000000 p95_ms=30.000000 max_ms=30.000000", output.ToString());
        Assert.Contains("median_ms=2.000000 p95_ms=3.000000 max_ms=3.000000", output.ToString());
        Assert.Contains("median_bytes=200 p95_bytes=300 max_bytes=300", output.ToString());
    }
}
