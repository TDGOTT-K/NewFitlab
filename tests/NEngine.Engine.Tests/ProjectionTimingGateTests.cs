using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ProjectionTimingGateTests
{
    [Theory]
    [InlineData(1, 3000.0001, 2400)]
    [InlineData(10, 3000.0001, 2400)]
    [InlineData(11, 3000.0001, 2400)]
    [InlineData(650, 3000.0001, 2400)]
    [InlineData(1, 3000, 2400.0001)]
    [InlineData(10, 3000, 2400.0001)]
    [InlineData(11, 3000, 2400.0001)]
    [InlineData(650, 3000, 2400.0001)]
    public void Any_tick_violation_fails_the_complete_horizon(int violation, double wall, double script)
    {
        var pass = true;
        for (var tick = 1; tick <= 650; tick++)
            pass &= ProjectionTimingGate.Passes(tick == violation ? wall : 1, tick == violation ? script : 1);
        Assert.False(pass);
        Assert.True(ProjectionTimingGate.Passes(3000, 2400));
    }
}
