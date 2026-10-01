using NEngine.Kernel.Determinism;
using Xunit;

namespace NEngine.Kernel.Tests.Determinism;

public sealed class DetMathTests
{
    private static long UlpDistance(double a, double b)
    {
        if (double.IsNaN(a) && double.IsNaN(b)) return 0;
        if (a == b) return 0;
        long ia = BitConverter.DoubleToInt64Bits(a), ib = BitConverter.DoubleToInt64Bits(b);
        if (ia < 0) ia = long.MinValue - ia;
        if (ib < 0) ib = long.MinValue - ib;
        return Math.Abs(ia - ib);
    }

    private static IEnumerable<double> Inputs(int seed, int count, double lo, double hi)
    {
        var random = new Random(seed);
        for (var i = 0; i < count; i++) yield return lo + (hi - lo) * random.NextDouble();
    }

    [Fact]
    public void ExpIsWithinOneUlpOfPlatform()
    {
        foreach (var x in Inputs(1, 200_000, -745, 709))
            Assert.True(UlpDistance(DetMath.Exp(x), Math.Exp(x)) <= 1, $"exp({x:R})");
        foreach (var x in Inputs(2, 50_000, -1, 1))
            Assert.True(UlpDistance(DetMath.Exp(x), Math.Exp(x)) <= 1, $"exp({x:R})");
    }

    [Fact]
    public void LogIsWithinOneUlpOfPlatform()
    {
        foreach (var x in Inputs(3, 200_000, 1e-300, 1e300))
            Assert.True(UlpDistance(DetMath.Log(x), Math.Log(x)) <= 1, $"log({x:R})");
        foreach (var x in Inputs(4, 50_000, 0.5, 2))
            Assert.True(UlpDistance(DetMath.Log(x), Math.Log(x)) <= 1, $"log({x:R})");
    }

    [Fact]
    public void PowIsWithinOneUlpOfPlatform()
    {
        var random = new Random(5);
        for (var i = 0; i < 200_000; i++)
        {
            var x = random.NextDouble() * 100;
            var y = (random.NextDouble() - 0.5) * 40;
            Assert.True(UlpDistance(DetMath.Pow(x, y), Math.Pow(x, y)) <= 1, $"pow({x:R},{y:R})");
        }
    }

    private static readonly double[] ExpSpecials =
        [double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0.0, -0.0, 1e-310, 709.782712893384,
         -745.1332191019412];

    private static readonly (double X, double Y)[] PowSpecials =
    [
        (0.0, 0.0), (-8.0, 1.0 / 3), (-2.0, 3.0), (-2.0, 2.0), (0.0, -1.0), (-0.0, -1.0), (-0.0, -3.0),
        (-0.0, 3.0), (1.0, double.NaN), (double.NaN, 0.0), (-1.0, double.PositiveInfinity), (4.0, 0.5),
        (2.0, 1024.0), (double.NegativeInfinity, 3.0), (-1.0, double.NegativeInfinity), (double.NegativeInfinity, -3.0),
        (0.5, double.NegativeInfinity), (1e-310, 2.0),
    ];

    [Fact]
    public void ExpSpecialValuesMatchPlatformExactly()
    {
        foreach (var x in ExpSpecials)
            Assert.Equal(BitConverter.DoubleToInt64Bits(Math.Exp(x)), BitConverter.DoubleToInt64Bits(DetMath.Exp(x)));
    }

    [Fact]
    public void PowSpecialValuesMatchPlatformExactly()
    {
        foreach (var (x, y) in PowSpecials)
            Assert.True(BitConverter.DoubleToInt64Bits(Math.Pow(x, y)) ==
                BitConverter.DoubleToInt64Bits(DetMath.Pow(x, y)),
                $"pow({x:R},{y:R}) platform={Math.Pow(x, y):R} det={DetMath.Pow(x, y):R}");
    }

    [Fact]
    public void PowUnderflowTieRoundsToEven() => Assert.Equal(0.0, DetMath.Pow(2.0, -1075.0));

    /// <summary>The table must stay within 1 ulp of the portable formula and be exactly zero from rank 73.</summary>
    [Fact]
    public void StackingPenaltyTableIsConsistentWithFormula()
    {
        for (var rank = 0; rank < StackingPenalty.ZeroFromRank; rank++)
        {
            var formula = DetMath.Exp(-DetMath.Pow(rank, 2) / 7.1289);
            Assert.True(UlpDistance(formula, StackingPenalty.ForRank(rank)) <= 1, $"rank {rank}");
        }
        for (var rank = StackingPenalty.ZeroFromRank; rank < 10_000; rank++)
            Assert.Equal(0.0, StackingPenalty.ForRank(rank));
    }

    /// <summary>Reference-machine check: the table holds exactly what the old engine computes with the Windows
    /// x64 CRT (Math.Exp(-Math.Pow(rank, 2) / 7.1289)). On other platforms the CRT is not the oracle.</summary>
    [Fact]
    public void StackingPenaltyTableMatchesOracleCrtOnWindows()
    {
        Assert.True(OperatingSystem.IsWindows(), "Raw CRT oracle requires Windows; use the patched suite on Linux.");
        for (var rank = 0; rank < 200; rank++)
            Assert.Equal(BitConverter.DoubleToInt64Bits(Math.Exp(-Math.Pow(rank, 2) / 7.1289)),
                BitConverter.DoubleToInt64Bits(StackingPenalty.ForRank(rank)));
    }

    [Fact]
    public void ScaleBIsExact()
    {
        foreach (var x in Inputs(6, 10_000, -1e10, 1e10))
            foreach (var n in new[] { -1100, -1074, -60, -1, 0, 1, 60, 1000 })
                Assert.Equal(BitConverter.DoubleToInt64Bits(Math.ScaleB(x, n)),
                    BitConverter.DoubleToInt64Bits(DetMath.ScaleB(x, n)));
    }
}
