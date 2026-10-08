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
}
