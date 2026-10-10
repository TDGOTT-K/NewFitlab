using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MiningYieldComparerTests
{
    [Theory]
    [InlineData("gnosis-10250-stowed", true)]
    [InlineData("gnosis-10250-deployed", true)]
    [InlineData("praxis-10250-stowed", true)]
    [InlineData("praxis-10250-deployed", true)]
    [InlineData("velator-10250-stowed", true)]
    [InlineData("velator-10250-deployed", true)]
    [InlineData("velator-1202-stowed", true)]
    [InlineData("velator-1202-deployed", true)]
    [InlineData("10250-stowed", false)]
    [InlineData("praxis-43700-deployed", false)]
    public void CapturedYieldScopeSurvivesMissingEdgesAndWrongValuesFail(string suffix, bool adopted)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/inventory-mining-drone-" + suffix + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate(); var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, c.Id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        Assert.Equal(adopted, refs[0].Item2.Items["drone:0"][77] != refs[1].Item2.Items["drone:0"][77]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId is 5030 or 17);
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), [463, 588, 486, 658]);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        var drone = fit.Items.Single(i => i.Path == "drone:0");
        var excluded = ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes;
        Assert.Equal(adopted ? 1 : 0, excluded.Count);
        Assert.Equal(adopted, excluded.Contains(new(drone.Index, 77)));
        actual.Items["drone:0"][77] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 77);
        if (!adopted) return;
        refs[0].Item2.Items["drone:0"].Remove(77);
        var gap = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps, gap.Gaps);
        Assert.DoesNotContain(gap.Mismatches, f => f.Target?.Attribute == 77);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        items[drone.Index] = drone with { Skills = new HashSet<int>() };
        Assert.Empty(ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes);
    }
}
