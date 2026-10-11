using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class CalibrationWarmupTests
{
    [Theory]
    [InlineData("init")]
    [InlineData("loop")]
    [InlineData("serialize")]
    public void ColdDelayIsWarmedWithoutChangingMeasuredQuota(string phase)
    {
        // Deterministic wall-time stall, independent of whether this run encounters cold JIT/OS contention.
        var module = $$$"""
            let paused = false, calls = 0;
            function pause() { if (!paused) { paused = true; while (getUsed() < 150) {} } }
            {{{(phase == "init" ? "pause();" : "")}}}
            let memory = {toJSON() { {{{(phase == "serialize" ? "pause();" : "")}}} return {}; }};
            function loop() {
                {{{(phase == "loop" ? "pause();" : "")}}}
                if (calls++ === {{{CalibrationBench.WarmupTicks + 1}}}) while (true) {}
            }
            """;
        var parameters = new ScriptParameters(100, Speed: 2);
        using var cold = new ScriptOwner(module, parameters);
        var failed = cold.Tick();
        Assert.True(failed.Limited);
        Assert.Equal(100, failed.UsedMs);
        Assert.Null(failed.Serialized);
        using var warmed = new ScriptOwner(module, parameters);
        CalibrationBench.WarmUp(warmed, phase);
        var measured = warmed.Tick();
        CalibrationBench.RequireSuccess(measured);
        Assert.Equal(measured.WallMs * 2, measured.UsedMs);
        var limited = warmed.Tick();
        Assert.True(limited.Limited);
        Assert.Equal(100, limited.UsedMs);
        Assert.Null(limited.Serialized);
        Assert.Throws<InvalidOperationException>(() => CalibrationBench.RequireSuccess(limited));
        using var broken = new ScriptOwner("throw new Error('warmup');", parameters);
        Assert.Throws<InvalidOperationException>(() => CalibrationBench.WarmUp(broken, phase));
    }
}
