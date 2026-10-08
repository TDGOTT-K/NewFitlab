using NEngine.Dogma.Fit;
using NEngine.Kernel.Determinism;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FitLockTimeTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e9)]
    [InlineData(1e9 + 1)]
    [InlineData(0.5)] // Both legacy durations valid; Pyfa would clamp at least one.
    [InlineData(1_500_000)] // Only the 400m duration falls below 1ms.
    public void OutsideDomainOmitsOnlyTheNewPair(double scan)
    {
        var stats = new Dictionary<string, double> { ["lock.scanres"] = scan, ["lock.range"] = 123 };
        FitStats.AddLockTimes(scan, stats);
        Assert.Equal(2, stats.Count);
        Assert.Equal(scan, stats["lock.scanres"]);
        Assert.Equal(123, stats["lock.range"]);
    }

    [Fact]
    public void CommonDurationBoundariesUseUnroundedValuesAndAdmitThePairTogether()
    {
        // Pin the approved DetMath boundaries, including adjacent representable scans.
        var small = DetMath.Log(40 + DetMath.Sqrt(1601));
        var large = DetMath.Log(400 + DetMath.Sqrt(160001));
        var slow = 40000 / 1800 / (small * small);
        var fast = 40000 / 0.001 / (large * large);
        foreach (var edge in new[] { slow, fast })
        foreach (var scan in new[] { Math.BitDecrement(edge), edge, Math.BitIncrement(edge) })
        {
            var a = 40000 / scan / (small * small);
            var b = 40000 / scan / (large * large);
            var admitted = a >= 0.001 && a <= 1800 && b >= 0.001 && b <= 1800;
            var stats = new Dictionary<string, double>();
            FitStats.AddLockTimes(scan, stats);
            Assert.Equal(admitted ? 2 : 0, stats.Count);
            if (!admitted) continue;
            Assert.Equal(a, stats["lock.time_40m_s"], 12);
            Assert.Equal(b, stats["lock.time_400m_s"], 12);
        }
        var interior = new Dictionary<string, double>();
        FitStats.AddLockTimes(825, interior);
        foreach (var radius in new[] { 40, 400 })
            Assert.Equal(40000 / 825.0 / Math.Pow(Math.Asinh(radius), 2), interior[$"lock.time_{radius}m_s"], 12);
    }

    [Theory]
    [InlineData("Rifter", true)]
    [InlineData("Raven", true)]
    [InlineData("Astrahus", false)]
    public void OnlyShipFitsEmitFixedSignatureTimes(string hull, bool present)
    {
        var fit = Eft.Parse(Shared.Data, $"[{hull}, lock domain]", SkillProfile.AllFive).Fit!;
        var result = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        Assert.Equal(present, result.Stats.ContainsKey("lock.time_40m_s"));
        Assert.Equal(present, result.Stats.ContainsKey("lock.time_400m_s"));
    }
}
