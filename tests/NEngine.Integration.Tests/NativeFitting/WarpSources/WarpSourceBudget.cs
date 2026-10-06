using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

// Test evidence writes reserve bytes before touching disk; no assertion/result is discarded on exhaustion.
internal static class WarpSourceBudget
{
    private static readonly object Gate = new();
    private static long reserved;
    private static long Limit => long.TryParse(Environment.GetEnvironmentVariable("T191_OUTPUT_LIMIT"),
        out var limit) ? limit : long.MaxValue;

    internal static void Reserve(long bytes)
    {
        lock (Gate)
        {
            if (bytes < 0 || bytes > Limit - reserved)
            {
                var signal = Environment.GetEnvironmentVariable("T191_BUDGET_SIGNAL");
                if (signal is not null) File.WriteAllText(signal, $"reserved={reserved}; requested={bytes}");
                throw new IOException("T191 evidence output budget exceeded before write.");
            }
            reserved += bytes;
        }
    }

    internal static void Write(string path, byte[] bytes)
    {
        Reserve(bytes.Length);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    internal static void RetainWrittenImport(long reservedUpper, long written)
    {
        Assert.InRange(written, 0, reservedUpper);
        lock (Gate) reserved -= reservedUpper - written;
    }
}
