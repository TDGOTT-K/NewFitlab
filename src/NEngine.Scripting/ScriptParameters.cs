namespace NEngine.Scripting;

// Spike-only rules-set parameters; no Game/Memory API or host admission contract yet.
internal readonly record struct ScriptParameters(
    double TickLimitMs = 100, int HeapMiB = 256, int StackBytes = 512 * 1024, double Speed = 1)
{
    public ScriptParameters() : this(100, 256, 512 * 1024, 1) { }
}

internal readonly record struct ScriptTick(
    double WallMs, double UsedMs, bool Limited, string? Serialized, string? Error)
{
    internal bool WatchdogExpired { get; init; }
    internal double WatchdogLimitMs { get; init; }
    internal double? WatchdogInterruptMs { get; init; }
    internal ScriptExceptionKind ExceptionKind { get; init; }
    internal string? ExceptionType { get; init; }
    internal string? ErrorDetails { get; init; }
    internal bool? ExceptionIsFatal { get; init; }
    internal bool ResourceLimited { get; init; }
    internal double QuotaMs { get; init; }
    internal double CalibrationSpeed { get; init; }
    internal int ManagedThreadId { get; init; }
    internal long StartedAt { get; init; }
    internal long Deadline { get; init; }
    internal long InterruptedAt { get; init; }
    internal long WatchdogEndedAt { get; init; }
    internal bool DeadlineReachedAtEnd { get; init; }
    internal long EndedAt { get; init; }
}

// Diagnostic exception path, independent of watchdog expiry and the public TIMEOUT projection.
internal enum ScriptExceptionKind { None, Interrupted, Fatal, StackLimit, Engine }
