using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class BombComparerTests
{
    [Theory]
    [InlineData("kb-12032", 114, 7)]
    [InlineData("kb-12032", 116, 7)]
    [InlineData("kb-12032", 117, 8.75)]
    [InlineData("kb-12032", 118, 7)]
    [InlineData("kb-12034", 116, 7250)]
    public void CapturedBombDamageIsAdoptedWithoutHidingWrongEngineValues(string id, int attribute, double expected)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate(); var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        const string path = "high:1/charge";
        Assert.Equal(expected, refs[0].Item2.Items[path][attribute]);
        Assert.NotEqual(expected, refs[1].Item2.Items[path][attribute]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId is 3024 or 3026 or 763);
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root),
            [460, 463, 486, 569, 587, 588, 658, 839]);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        var bomb = fit.Items.Single(i => i.Path == path);
        var excluded = ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes;
        Assert.Equal(4, excluded.Count); Assert.All(excluded, a => Assert.Equal(bomb.Index, a.Item));
        actual.Items[path][attribute] = refs[1].Item2.Items[path][attribute];
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == attribute);
        refs[0].Item2.Items[path].Remove(attribute);
        var gap = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps, gap.Gaps); Assert.Empty(gap.Mismatches); Assert.Empty(gap.Disputes);
        actual.Items["high:2/charge"][attribute] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == attribute);
        actual.Items[path][161] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 161);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        items[bomb.Index] = bomb with { Skills = new HashSet<int>() };
        Assert.Empty(ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes);
        items[bomb.Index] = bomb;
        foreach (var m in fit.Items.Where(i => i.Kind == ItemKind.Module).ToArray())
            items[m.Index] = m with { State = ModuleState.Offline };
        Assert.Empty(ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes);
    }
}
