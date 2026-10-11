using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class ConduitSelectorComparerTests
{
    [Fact]
    public void CapturedSelectorKeepsAuthorityFailuresGapsAndUnrelatedDisputes()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-22440.json"));
        var fit = FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, c.Eft, c.Skills).Fit!);
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
        {
            var r = CaseFiles.ReadReference(root, s, c.Id)!;
            return (s, r with { Items = new() { ["high:1"] = r.Items["high:1"] }, Stats = [] },
                CaseFiles.ReadQuirks(root, s));
        }).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        Assert.Equal(0, refs[0].Item2.Items["high:1"][3321]);
        Assert.Equal(3322, refs[1].Item2.Items["high:1"][3321]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 8467);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        Assert.Contains("pyfa=0 legacy=3322", Assert.Single(judged.Adjudications).Detail);
        Assert.Equal(1, judged.Agreement["pyfa"].Total - judged.Agreement["pyfa"].Agree);
        refs[1].Item2.Items["high:1"][3321] = 3323;
        actual.Items["high:1"][3321] = 3323;
        Assert.Empty(comparer.Judge(fit, actual, refs).Mismatches);
        refs[1].Item2.Items["high:1"][3321] = 3322;
        actual.Items["high:1"][3321] = 0;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 3321);
        actual.Items["high:1"].Remove(3321);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 3321);
        actual.Items["high:1"][3321] = 3322;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs["high:1"]; outputs.Remove("high:1");
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 3321);
        outputs["high:1"] = output;
        refs[1].Item2.Items["high:1"].Remove(3321);
        var missing = comparer.Judge(fit, actual, refs);
        Assert.Empty(missing.Mismatches); Assert.Empty(missing.Disputes);
        Assert.Equal(judged.Gaps + 1, missing.Gaps);
        refs[1].Item2.Items.Remove("high:1");
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        Assert.Equal(1, comparer.Judge(fit, actual, [refs[0]]).Gaps);
        refs[0].Item2.Items.Remove("high:1");
        Assert.Equal(1, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items["high:1"] = new() { [3321] = 0, [3318] = 0 };
        refs[1].Item2.Items["high:1"] = new() { [3321] = 3322, [3318] = 3320 };
        refs[0].Item2.Items["ship"] = new() { [3321] = 0 };
        refs[1].Item2.Items["ship"] = new() { [3321] = 3322 };
        var unrelated = comparer.Judge(fit, actual, refs);
        Assert.Contains(unrelated.Disputes, f => f.Target?.Attribute == 3318);
        Assert.Contains(unrelated.Disputes, f => f.Target?.Attribute == 3321 && f.Detail.StartsWith("ship "));
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == "high:1");
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            items[module.Index] = module with { State = state };
            Assert.Single(comparer.Judge(fit, actual, refs).Adjudications);
        }
        items[module.Index] = module with { TypeId = 63140 };
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
        items[module.Index] = module with { Other = items.First(i => i.Kind == ItemKind.Charge).Index };
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
        items[module.Index] = module with { Kind = ItemKind.Drone };
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
    }
}
