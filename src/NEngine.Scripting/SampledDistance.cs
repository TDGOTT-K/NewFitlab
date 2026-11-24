namespace NEngine.Scripting;

/// <summary>Distance used for owner observations and directional range boundaries.</summary>
internal static class SampledDistance
{
    internal static double Measure(double x, double y, double z, out bool useHypot)
    {
        // Preserve the observation's ordered sum of squares for ordinary offsets. For a nonzero
        // offset whose square overflows or underflows, keep the existing Hypot fallback.
        var squared = Squared(x, y, z);
        useHypot = !double.IsNormal(squared) && (x != 0 || y != 0 || z != 0);
        return useHypot ? Hypot(x, y, z) : Math.Sqrt(squared);
    }

    internal static double Squared(double x, double y, double z) =>
        x * x + y * y + z * z;

    internal static double Hypot(double x, double y, double z) => double.Hypot(double.Hypot(x, y), z);
}
