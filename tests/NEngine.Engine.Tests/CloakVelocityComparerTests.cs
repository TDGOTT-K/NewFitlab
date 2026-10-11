using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CloakVelocityComparerTests
{
    [Fact]
    public void FittedSourceKeepsAuthorityFailuresGapsAndUnrelatedComparisons()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-11182.json"));
        var fit = FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!);
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, c.Id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), [460, 569, 587, 839, 1578]);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        var verdict = Assert.Single(judged.Adjudications);
        Assert.Contains("auto-decision #352 authority=legacy", verdict.Detail);
        const string path = "high:1";
        Assert.Equal(1, refs[0].Item2.Items[path][306]);
        Assert.Equal(1.25, refs[1].Item2.Items[path][306]);
        Assert.Equal(1.25, actual.Items[path][306]);
        Assert.Equal(1, judged.Agreement["pyfa"].Total - judged.Agreement["pyfa"].Agree);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 8133);
        Assert.Single(comparer.Judge(fit, actual, refs).Adjudications);
        actual.Items[path][306] = 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 306);
        actual.Items[path].Remove(306);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 306);
        actual.Items[path][306] = 1.25;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs[path]; outputs.Remove(path);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 306);
        outputs[path] = output;
        refs[1].Item2.Items[path].Remove(306);
        var missing = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps + 1, missing.Gaps); Assert.Empty(missing.Mismatches);
        Assert.Contains(missing.Adjudications, f => f.Detail.Contains("authority=missing legacy"));
        refs[0].Item2.Items[path].Remove(306);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[1].Item2.Items.Remove(path);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        Assert.Equal(1, comparer.Judge(fit, actual, []).Gaps);
        refs[0].Item2.Items[path][306] = 1;
        Assert.Contains(comparer.Judge(fit, actual, [refs[0]]).Adjudications,
            f => f.Detail.Contains("authority=missing legacy"));
        refs[1].Item2.Items[path] = new() { [306] = 1.25 };
        refs[0].Item2.Items["ship"][37] = 100;
        refs[1].Item2.Items["ship"][37] = 200;
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 37);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == path);
        refs[1].Item2.DataMismatch.Add((module.TypeId, 306));
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[1].Item2.DataMismatch.Clear();
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            items[module.Index] = module with { State = state };
            Assert.Single(comparer.Judge(fit, actual, refs).Adjudications);
        }
        items[module.Index] = module with { Skills = new HashSet<int>() };
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 306);
        items[module.Index] = module;
        var hull = items.Single(i => i.Kind == ItemKind.Hull);
        items[hull.Index] = hull with { TypeId = 11172 }; // Helios has cloak CPU, but no8133 channel.
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 306);
    }
}
