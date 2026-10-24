using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NEngine.Scripting;

// Raw calling-thread user+kernel cycles, not CPU milliseconds, stack partitions or scheduler/wait state.
// Read brackets and cold observer cost stay inside the original accounting; nothing is deducted/prewarmed.
internal readonly record struct ScriptThreadCycles(
    uint OsThreadId, ulong? Cycles, int Error, long ReadStartedAt, long ReadEndedAt)
{
    public string Status => Cycles.HasValue && Error == 0 ? "CAPTURED" : "ERROR";

    internal static ScriptThreadCycles? Capture()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var started = Stopwatch.GetTimestamp();
        // Calling-thread pseudo-handle only: no handle acquisition/enumeration, and must not be closed.
        var success = QueryThreadCycleTime(new IntPtr(-2), out var cycles);
        var error = success ? 0 : Marshal.GetLastPInvokeError();
        var thread = GetCurrentThreadId();
        return new(thread, success ? cycles : null, error, started, Stopwatch.GetTimestamp());
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetCurrentThreadId();
}
