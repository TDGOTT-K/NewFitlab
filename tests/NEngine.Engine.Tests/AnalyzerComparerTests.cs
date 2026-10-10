using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AnalyzerComparerTests
{
    [Theory]
    [InlineData("41533-online", 25, 30)]
    [InlineData("41533-active", 25, 30)]
    [InlineData("41534-online", 35, 40)]
    [InlineData("41534-active", 35, 40)]
    [InlineData("49791-online", 31, 36)]
    [InlineData("49791-active", 31, 36)]
    [InlineData("93912-online", 35, 40)]
    [InlineData("93912-active", 35, 40)]
    [InlineData("22175-online", 25, 25)]
    public void CapturedStrengthScopeSurvivesMissingEdgesAndWrongValuesFail(string suffix, double pyfa, double legacy)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/inventory-hacking-" + suffix + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, c.Id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        const string PathKey = "med:0";
        Assert.Equal(pyfa, refs[0].Item2.Items[PathKey][1910]);
        Assert.Equal(legacy, refs[1].Item2.Items[PathKey][1910]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 5460);
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), [463, 588]);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        var module = fit.Items.Single(i => i.Path == PathKey);
        Assert.Equal(pyfa != legacy, ReferenceExclusions.For("pyfa", fit, Shared.Data)
            .Attributes.Contains(new(module.Index, 1910)));
        Assert.Empty(ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes);
        actual.Items[PathKey][1910] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 1910);
        if (pyfa == legacy) return;
        refs[1].Item2.Items[PathKey].Remove(1910);
        var gap = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps, gap.Gaps);
        Assert.DoesNotContain(gap.Mismatches, f => f.Target?.Attribute == 1910);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        items[module.Index] = module with { Skills = new HashSet<int> { 21718 } };
        Assert.DoesNotContain(new(module.Index, 1910), ReferenceExclusions.For("pyfa", fit, Shared.Data).Attributes);
    }
}
