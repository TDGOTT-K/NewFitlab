using System.ComponentModel;
using System.Runtime.InteropServices;

namespace NEngine.Scripting;

// Cumulative CPU on this OS thread, including its native calls, not other V8/CLR/background threads.
// Windows FILETIME CPU units are 100 ns, not QPC. No thread/process enumeration or file IO.
// Units do not imply precision: short measured CPU intervals can quantize to zero.
internal readonly record struct ScriptThreadCpu(uint OsThreadId, long KernelTicks, long UserTicks)
{
    internal static ScriptThreadCpu? Capture()
    {
        if (!OperatingSystem.IsWindows()) return null;
        // GetCurrentThread pseudo-handle refers only to the calling thread and must not be closed.
        if (!GetThreadTimes(new IntPtr(-2), out _, out _, out var kernel, out var user))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        return new(GetCurrentThreadId(), kernel, user);
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetThreadTimes(IntPtr thread, out long creation, out long exit,
        out long kernel, out long user);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetCurrentThreadId();
}

// Synchronous calling-thread allocation; not native V8 allocation, total/live heap or allocation blocking.
internal readonly record struct ScriptWorkCounters(
    long AllocatedBytes, ScriptThreadCpu? CpuBefore, ScriptThreadCpu? CpuAfter);
