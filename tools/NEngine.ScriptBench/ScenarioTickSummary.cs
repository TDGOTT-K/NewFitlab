using System.Globalization;

internal static class ScenarioTickSummary
{
    // Reporting only: preserve chronological input and pairing for subsequent raw output consumers.
    internal static void Write<T>(TextWriter output, string name, string phase, List<T> samples,
        string unit, string format) where T : IComparable<T>, IFormattable
    {
        var sorted = samples.ToArray();
        Array.Sort(sorted);
        var p95 = (int)Math.Ceiling(sorted.Length * 0.95) - 1;
        string Value(int index) => sorted[index].ToString(format, CultureInfo.InvariantCulture);
        output.WriteLine($"scenario={name} phase={phase} n={sorted.Length} " +
            $"median_{unit}={Value(sorted.Length / 2)} p95_{unit}={Value(p95)} " +
            $"max_{unit}={Value(sorted.Length - 1)}");
    }
}
