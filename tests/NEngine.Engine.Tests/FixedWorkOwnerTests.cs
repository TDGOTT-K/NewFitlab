using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FixedWorkOwnerTests
{
    [Theory, InlineData(false), InlineData(true)]
    public void Benchmark_headroom_uses_actual_normalized_quota_and_keeps_missing_boundaries(bool limited)
    {
        var execution = new ScriptExecutionDiagnostics(100, 200, 190, 195, 0, 2, false, null, null, null, null)
        { NativeReturns = new() { PrepareReturnedAt = 110, InvokeReturnedAt = limited ? null : 150 } };
        var sample = new ScriptTick(10, limited ? 40 : 5, limited, null, null)
        { WatchdogLimitMs = 20, Execution = execution };
        var row = FixedWorkOwner.Capture("red", sample);
        Assert.Equal(40, row.TickQuotaMs);
        Assert.Equal(limited ? 0 : 35, row.TickHeadroomMs);
        Assert.Equal(limited ? -20 : 15, row.BaseHeadroomMs);
        Assert.Equal(limited, row.Limited);
        Assert.NotNull(row.PrepareReturnMs);
        Assert.Null(row.ModuleReturnMs);
        Assert.Null(row.SerializeReturnMs);
        Assert.Equal(limited, row.InvokeBoundarySpanMs is null);
        Assert.Equal(execution, row.Execution);
    }
}
