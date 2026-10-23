using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ProjectionTimingGateTests
{
    [Theory]
    [InlineData(1, 1000.0001, 800)]
    [InlineData(10, 1000.0001, 800)]
    [InlineData(11, 1000.0001, 800)]
    [InlineData(650, 1000.0001, 800)]
    [InlineData(1, 1000, 800.0001)]
    [InlineData(10, 1000, 800.0001)]
    [InlineData(11, 1000, 800.0001)]
    [InlineData(650, 1000, 800.0001)]
    public void Any_tick_violation_fails_the_complete_horizon(int violation, double wall, double script)
    {
        var pass = true;
        for (var tick = 1; tick <= 650; tick++)
            pass &= ProjectionTimingGate.Passes(tick == violation ? wall : 1, tick == violation ? script : 1);
        Assert.False(pass);
        Assert.True(ProjectionTimingGate.Passes(1000, 800));
    }
}
