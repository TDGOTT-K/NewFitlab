using System.Diagnostics;
using NEngine.Scripting;

internal sealed record FixedWorkOwner(string Owner, double CompletionMs, double UsedMs, double TickQuotaMs,
    double TickHeadroomMs, double BaseHeadroomMs, bool Limited, string? Error,
    double? PrepareReturnMs, double? ModuleReturnMs, double? InvokeReturnMs, double? SerializeReturnMs,
    double? InvokeBoundarySpanMs, ScriptExecutionDiagnostics Execution)
{
    internal static FixedWorkOwner Capture(string owner, ScriptTick tick)
    {
        var execution = tick.Execution;
        var returns = execution.NativeReturns;
        double? Since(long? stamp) => stamp.HasValue
            ? Stopwatch.GetElapsedTime(execution.StartedAt, stamp.Value).TotalMilliseconds : null;
        var invokeStart = returns?.ModuleReturnedAt ?? returns?.PrepareReturnedAt;
        var invokeEnd = returns?.InvokeReturnedAt;
        double? invoke = invokeStart.HasValue && invokeEnd.HasValue
            ? Stopwatch.GetElapsedTime(invokeStart.Value, invokeEnd.Value).TotalMilliseconds : null;
        var quota = tick.WatchdogLimitMs * execution.Speed;
        return new(owner, tick.WallMs, tick.UsedMs, quota, quota - tick.UsedMs, 20 - tick.UsedMs,
            tick.Limited, tick.Error, Since(returns?.PrepareReturnedAt), Since(returns?.ModuleReturnedAt),
            Since(returns?.InvokeReturnedAt), Since(returns?.SerializeReturnedAt), invoke, execution);
    }
}
