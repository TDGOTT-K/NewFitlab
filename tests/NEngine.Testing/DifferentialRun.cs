using System.Diagnostics;

namespace NEngine.Testing;

public interface IBoundaryAdapter
{
    BoundaryProjection AdvanceAndProject(long timeUs);
}

public sealed record DifferentialReceipt(string Fixture, string OracleCommit, int ComparedBoundaries,
    long? FirstFailedBoundary, DifferenceResult Difference, TimeSpan Elapsed);

public static class DifferentialRun
{
    /// <summary>Stop at the first differing boundary. Budget is also enforced by the enclosing test process.</summary>
    public static DifferentialReceipt Compare(string fixture, string oracleCommit, IBoundaryAdapter oracle,
        IBoundaryAdapter candidate, IReadOnlyList<long> boundaries, TimeSpan timeout, int maxBoundaries = 1000,
        int detailLimit = 16)
    {
        if (boundaries.Count == 0 || boundaries.Count > maxBoundaries || timeout <= TimeSpan.Zero)
            throw new ArgumentException("A finite nonempty boundary schedule and time budget are required.");
        for (var i = 0; i < boundaries.Count; i++)
            if (boundaries[i] < 0 || (i > 0 && boundaries[i] <= boundaries[i - 1]))
                throw new ArgumentException("Boundaries must be strictly increasing and nonnegative.");
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < boundaries.Count; i++)
        {
            var expected = oracle.AdvanceAndProject(boundaries[i]);
            var actual = candidate.AdvanceAndProject(boundaries[i]);
            if (expected.TimeUs != boundaries[i] || actual.TimeUs != boundaries[i])
                throw new ProjectionContractException("timeUs", "adapter projected the wrong requested boundary");
            if (clock.Elapsed > timeout) throw new TimeoutException("Bounded differential run exceeded time budget.");
            var difference = ExactDifference.Compare(expected, actual, detailLimit);
            if (!difference.Equal) return new(fixture, oracleCommit, i + 1, boundaries[i], difference, clock.Elapsed);
        }
        return new(fixture, oracleCommit, boundaries.Count, null, new(0, Array.Empty<Difference>()), clock.Elapsed);
    }
}
