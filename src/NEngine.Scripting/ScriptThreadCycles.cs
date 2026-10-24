using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NEngine.Scripting;

// Temporary #835 own-thread probe. Cycles include user/kernel work, not elapsed time or ready/wait state.
internal readonly record struct ScriptThreadCycles(
    uint OsThreadId, ulong? Cycles, int Error, long ReadStartedAt, long ReadEndedAt)
{
    internal static ScriptThreadCycles? Capture()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var started = Stopwatch.GetTimestamp();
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
