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
}
