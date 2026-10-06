using System.Diagnostics;

namespace NEngine.Kernel.Diagnostics;

/// <summary>
/// Internal invariants. Compiled out of Release builds (arguments are not even evaluated), so they cost nothing
/// in production and are the only sanctioned place for "just in case" checks (AGENTS.md §2).
/// </summary>
public static class Invariant
{
    [Conditional("DEBUG")]
    public static void Check(bool condition, string message)
    {
        if (!condition) throw new InvariantException(message);
    }
}

/// <summary>An internal defect. Never caught.</summary>
public sealed class InvariantException(string message) : Exception(message);
