using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class FittingCpuComparerTests
{
    [Fact]
    public void CapturedCpuPresentationKeepsAuthorityFailuresGapsAndUnrelatedDisputes()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-81008.json"));
        var fit = FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!);
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
        {
            var r = CaseFiles.ReadReference(root, s, c.Id)!;
            return (s, r with { Items = new() { ["high:1"] = r.Items["high:1"] }, Stats = [] },
                CaseFiles.ReadQuirks(root, s));
        }).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var cpu = actual.Items["high:1"][50];
        Assert.Equal(2.93, refs[0].Item2.Items["high:1"][50]);
        Assert.Equal(2.9249999999999994, refs[1].Item2.Items["high:1"][50]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 12127);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        Assert.Contains(judged.Adjudications, f => f.Detail.Contains("pyfa=2.93 legacy=2.9249999999999994"));
        Assert.Equal(1, judged.Agreement["pyfa"].Total - judged.Agreement["pyfa"].Agree);
        actual.Items["high:1"][50] = cpu + 0.01;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 50);
        actual.Items["high:1"][50] = cpu;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs["high:1"]; outputs.Remove("high:1");
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 50);
        outputs["high:1"] = output;
        refs[1].Item2.Items["high:1"].Remove(50);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[1].Item2.Items.Remove("high:1");
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        Assert.Equal(3, comparer.Judge(fit, actual, [refs[0]]).Gaps);
        refs[0].Item2.Items.Remove("high:1");
        Assert.Equal(3, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items["high:1"] = new() { [50] = 2.93, [30] = 100 };
        refs[1].Item2.Items["high:1"] = new() { [50] = cpu, [30] = 1 };
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 30);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == "high:1");
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            items[module.Index] = module with { State = state };
            Assert.Equal(3, comparer.Judge(fit, actual, refs).Adjudications.Count);
        }
        items[module.Index] = module with { GroupId = 55 };
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 50);
        items[module.Index] = module;
        var hull = items.Single(i => i.Kind == ItemKind.Hull);
        items[hull.Index] = hull with { TypeId = 587 };
        var ordinary = comparer.Judge(fit, actual, refs);
        Assert.Empty(ordinary.Adjudications);
        Assert.Contains(ordinary.Disputes, f => f.Target?.Attribute == 50);
    }
}
