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
    internal ScriptExecutionDiagnostics Execution { get; init; }
    internal ScriptRuntimeCallDiagnostics? RuntimeCall { get; init; }
}

// Optional call boundary, distinct from the existing timed work after CancelInterrupt.
internal readonly record struct ScriptRuntimeCallDiagnostics(long EnteredAt, long ReturnedAt, int ManagedThreadId)
{
    internal ScriptPrepareDiagnostics? Prepare { get; init; }
    internal ScriptWorkCounters Counters { get; init; }
}

// Absolute QPC: Quote is now an empty legacy span; Format covers primitive argument-array construction.
// Quoted/Prepare lengths are zero when no generated JS source exists. Parsing stays in runtime Prepare.
// Gaps outside these spans remain unpartitioned. Lengths are UTF-16 chars, not bytes or allocation amounts.
// Optional under captureDiagnostics; no timestamps or lengths are read on the disabled path.
internal readonly record struct ScriptPrepareDiagnostics(
    long QuoteEnteredAt, long QuoteReturnedAt, long FormatEnteredAt, long FormatReturnedAt,
    int MemoryLengthChars, int ObservationLengthChars, int QuotedLengthChars, int PrepareLengthChars)
{
    internal ScriptWorkCounters Counters { get; init; }
}

// Raw observations only: an interrupted exception is not proof of a heap limit or host contention.
internal readonly record struct ScriptExecutionDiagnostics(
    long StartedAt, long EndedAt, long DeadlineAt, long CheckedAt, long InterruptedAt,
    double Speed, bool ResourceLimited, string? ExceptionType, bool? ExceptionFatal,
    long? ExceptionAt, string? ExceptionPhase)
{
    public ScriptNativeReturns? NativeReturns { get; init; }
}

// Opt-in managed observations after successful native calls, not JS subphase or CPU-time measurements.
// Null means skipped/unreached; BeforeEndAt precedes End's gate acquisition, not just its clock read.
internal sealed class ScriptNativeReturns
{
    public long? PrepareReturnedAt { get; set; }
    public long? ModuleReturnedAt { get; set; }
    public long? InvokeReturnedAt { get; set; }
    public long? SerializeReturnedAt { get; set; }
    public long? BeforeEndAt { get; set; }
    public ScriptThreadCycles? InvokeCycles { get; set; }
    public ScriptThreadCycles? SerializeCycles { get; set; }
    public bool? SameCycleThread => InvokeCycles is { } before && SerializeCycles is { } after
        ? before.OsThreadId == after.OsThreadId : null;
}
