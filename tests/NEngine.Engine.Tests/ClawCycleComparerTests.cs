using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ClawCycleComparerTests
{
    [Fact]
    public void CapturedCyclesKeepAuthorityFailuresGapsAndUnrelatedDisputes()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-11196.json"));
        var fit = FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!);
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, c.Id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), [460, 568, 587, 804]);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        Assert.Equal(3, judged.Adjudications.Count);
        Assert.Equal(3, judged.Agreement["pyfa"].Total - judged.Agreement["pyfa"].Agree);
        foreach (var path in new[] { "high:0", "high:1", "high:2" })
        {
            Assert.Equal(1681.004562283681, refs[0].Item2.Items[path][51]);
            Assert.Equal(1553.0079935478493, refs[1].Item2.Items[path][51]);
            Assert.Equal(refs[1].Item2.Items[path][51], actual.Items[path][51]);
        }
        Assert.All(judged.Adjudications, f => Assert.Contains("auto-decision #345 authority=legacy", f.Detail));
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 4464);
        Assert.Equal(3, comparer.Judge(fit, actual, refs).Adjudications.Count);
        const string target = "high:0";
        var cycle = actual.Items[target][51];
        actual.Items[target][51] = refs[0].Item2.Items[target][51];
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 51);
        actual.Items[target].Remove(51);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 51);
        actual.Items[target][51] = cycle;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs[target]; outputs.Remove(target);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 51);
        outputs[target] = output;
        refs[1].Item2.Items[target].Remove(51);
        var missing = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps + 1, missing.Gaps); Assert.Empty(missing.Mismatches);
        Assert.Contains(missing.Adjudications, f => f.Detail.Contains("authority=missing legacy"));
        refs[0].Item2.Items[target].Remove(51);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[1].Item2.Items.Remove(target);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        Assert.Equal(3, comparer.Judge(fit, actual, []).Gaps);
        Assert.All(comparer.Judge(fit, actual, [refs[0]]).Adjudications,
            f => Assert.Contains("authority=missing legacy", f.Detail));
        refs[0].Item2.Items[target][51] = refs[0].Item2.Items["high:1"][51];
        refs[1].Item2.Items[target] = new() { [51] = cycle };
        refs[0].Item2.Items[target][54] = 100;
        refs[1].Item2.Items[target][54] = 200;
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 54);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == target);
        refs[1].Item2.DataMismatch.Add((module.TypeId, 51));
        Assert.Equal(judged.Gaps + 3, comparer.Judge(fit, actual, refs).Gaps);
        refs[1].Item2.DataMismatch.Clear();
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            items[module.Index] = module with { State = state };
            var stateOutcome = comparer.Judge(fit, actual, refs);
            Assert.Equal(3, stateOutcome.Adjudications.Count(f => f.Target?.Attribute == 51));
            Assert.Equal(state == ModuleState.Offline ? 1 : 0,
                stateOutcome.Adjudications.Count(f => f.Target?.Attribute == 54));
        }
        items[module.Index] = module with { Skills = new HashSet<int>() };
        Assert.Equal(2, comparer.Judge(fit, actual, refs).Adjudications.Count);
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 51);
        items[module.Index] = module;
        items[1] = items[1] with { TypeId = 587 };
        var ordinary = comparer.Judge(fit, actual, refs);
        Assert.Empty(ordinary.Adjudications);
        Assert.Equal(3, ordinary.Disputes.Count(f => f.Target?.Attribute == 51));
    }
}
