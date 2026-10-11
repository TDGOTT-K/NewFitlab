using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class SensorStackingComparerTests
{
    [Theory]
    [InlineData("kb-12731", true)]
    [InlineData("kb-1944", false)]
    [InlineData("kb-12729", false)]
    public void OnlyConflictingPyfaSensorValuesAreExcludedAndLegacyStillJudges(string id, bool conflict)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
        {
            var r = CaseFiles.ReadReference(root, s, id)!;
            return (s, r with { Items = new() { ["ship"] = new() { [564] = r.Items["ship"][564] } },
                Stats = new() { ["lock.scanres"] = r.Stats["lock.scanres"] } }, CaseFiles.ReadQuirks(root, s));
        }).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var result = fit.Evaluate();
        var outcome = comparer.Judge(fit, result, refs);
        Assert.Empty(outcome.Mismatches); Assert.Empty(outcome.Disputes);
        Assert.Equal(conflict ? 2 : 0, outcome.Gaps);
        Assert.Equal(conflict ? (0, 0) : (2, 2), outcome.Agreement["pyfa"]);
        Assert.Equal((2, 2), outcome.Agreement["legacy"]);
        result.Items["ship"][564] += 10;
        ((Dictionary<string, double>)result.Stats)["lock.scanres"] += 10;
        Assert.Equal(2, comparer.Judge(fit, result, refs).Mismatches.Count);
        refs[0].Item2.Items["ship"][564] += 20;
        refs[0].Item2.Stats["lock.scanres"] += 20;
        Assert.Equal(conflict ? 0 : 2, comparer.Judge(fit, result, refs).Disputes.Count);
    }

    [Theory]
    [InlineData("conflict", true)]
    [InlineData("cloak-only", false)]
    [InlineData("stabilizer-only", false)]
    [InlineData("cloak-offline", true)] // Effect854 is passive: offline does not remove its scan penalty.
    [InlineData("stabilizer-offline", false)]
    public void OptionalLockTimesKeepAuthorityGapsRawValuesAndIndependentComparisons(string control, bool conflict)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var id = "lock-cloak-" + control;
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, c.Skills).Fit!, c.States, c.DroneActive));
        string[] keys = ["lock.time_40m_s", "lock.time_400m_s", "lock.range"];
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
        {
            var r = CaseFiles.ReadReference(root, s, id)!;
            return (s, r with { Items = new(), Stats = keys.ToDictionary(k => k, k => r.Stats[k]) },
                CaseFiles.ReadQuirks(root, s));
        }).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var result = fit.Evaluate();
        var raw = refs[0].Item2.Stats["lock.time_40m_s"];
        var outcome = comparer.Judge(fit, result, refs);
        Assert.Empty(outcome.Mismatches); Assert.Empty(outcome.Disputes);
        Assert.Equal(conflict ? 2 : 0, outcome.Gaps);
        Assert.Equal(conflict ? (1, 1) : (3, 3), outcome.Agreement["pyfa"]);
        Assert.Equal((3, 3), outcome.Agreement["legacy"]);
        Assert.Equal(raw, refs[0].Item2.Stats["lock.time_40m_s"]);
        var absentAuthority = comparer.Judge(fit, result, refs.Take(1).ToArray());
        Assert.Equal(conflict ? 2 : 0, absentAuthority.Gaps);
        Assert.Equal(conflict ? (1, 1) : (3, 3), absentAuthority.Agreement["pyfa"]);
        var legacyTime = refs[1].Item2.Stats["lock.time_400m_s"];
        refs[1].Item2.Stats.Remove("lock.time_400m_s");
        var missingField = comparer.Judge(fit, result, refs);
        Assert.Equal(conflict ? 2 : 0, missingField.Gaps);
        Assert.Equal((2, 2), missingField.Agreement["legacy"]);
        refs[1].Item2.Stats["lock.time_400m_s"] = legacyTime;
        var stats = (Dictionary<string, double>)result.Stats;
        foreach (var key in keys) stats[key] += 10;
        Assert.Equal(3, comparer.Judge(fit, result, refs).Mismatches.Count);
        stats.Remove("lock.time_40m_s");
        Assert.Equal(3, comparer.Judge(fit, result, refs).Mismatches.Count);
        foreach (var key in keys) refs[0].Item2.Stats[key] += 20;
        Assert.Equal(conflict ? 1 : 3, comparer.Judge(fit, result, refs).Disputes.Count);
    }
}
