using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class IndustrialConsumptionComparerTests
{
    [Theory]
    [InlineData("inventory-mining-drone-rorqual-41030-core-active-deployed", "high:0")]
    [InlineData("inventory-mining-drone-rorqual-41030-core-online-deployed", "high:0")]
    [InlineData("kb-28352", "high:1")]
    public void AdoptedFuelScopeSurvivesMissingEdgesAndWrongValuesFail(string id, string path)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate(); var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        Assert.Equal(1250, refs[0].Item2.Items[path][714]); Assert.Equal(937.5, refs[1].Item2.Items[path][714]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 3267);
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.DoesNotContain(judged.Disputes, f => f.Target?.Attribute == 714);
        actual.Items[path][714] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 714);
        refs[1].Item2.Items[path].Remove(714);
        var gap = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps, gap.Gaps); Assert.DoesNotContain(gap.Mismatches, f => f.Target?.Attribute == 714);
        var items = Assert.IsType<List<FitItem>>(fit.Items); var core = items.Single(i => i.Path == path);
        items[core.Index] = core with { Skills = new HashSet<int>() };
        Assert.DoesNotContain(new(core.Index, 714), ReferenceExclusions.For("pyfa", fit, Shared.Data).Attributes);
    }
}
