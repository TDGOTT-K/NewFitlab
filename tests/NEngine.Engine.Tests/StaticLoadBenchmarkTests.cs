using NEngine.Data;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StaticLoadBenchmarkTests
{
    [Fact]
    public void Fixed_limit_is_inclusive_and_invalid_loaded_data_fails()
    {
        Assert.True(StaticLoadBenchmark.Passes(1000, true));
        Assert.False(StaticLoadBenchmark.Passes(1000.001, true));
        Assert.False(StaticLoadBenchmark.Passes(1, false));
    }

    [Fact]
    public void Validation_requires_pinned_identity_and_complete_real_dogma()
    {
        var data = Shared.Data;
        Assert.True(StaticLoadBenchmark.ValidData(data, data.Build, data.SourceSha256));
        Assert.False(StaticLoadBenchmark.ValidData(data, data.Build + 1, data.SourceSha256));
        Assert.False(StaticLoadBenchmark.ValidData(data, data.Build, "wrong source"));
        var subset = StaticData.FromTables(new StaticTables { Build = data.Build, SourceSha256 = data.SourceSha256 });
        Assert.False(StaticLoadBenchmark.ValidData(subset, data.Build, data.SourceSha256));
    }
}
