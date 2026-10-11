using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class CapitalRepairPowerComparerTests
{
    [Fact]
    public void CapturedPowerKeepsAuthorityFailuresGapsAndUnrelatedDisputes()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-37607.json"));
        var fit = FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, c.Eft, c.Skills).Fit!);
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
        {
            var r = CaseFiles.ReadReference(root, s, c.Id)!;
            return (s, r with { Items = new() { ["low:0"] = r.Items["low:0"] }, Stats = [] },
                CaseFiles.ReadQuirks(root, s));
        }).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var power = actual.Items["low:0"][30];
        Assert.Equal(130921.88, refs[0].Item2.Items["low:0"][30]);
        Assert.Equal(130921.875, power);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 5268);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        Assert.Equal(2, judged.Adjudications.Count);
        Assert.Contains(judged.Adjudications, f => f.Detail.Contains("pyfa=130921.88 legacy=130921.875"));
        Assert.Equal(1, judged.Agreement["pyfa"].Total - judged.Agreement["pyfa"].Agree);
        actual.Items["low:0"][30] = power + 0.01;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 30);
        actual.Items["low:0"].Remove(30);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 30);
        actual.Items["low:0"][30] = power;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs["low:0"]; outputs.Remove("low:0");
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 30);
        outputs["low:0"] = output;
        refs[1].Item2.Items["low:0"].Remove(30);
        var missingValue = comparer.Judge(fit, actual, refs);
        Assert.Empty(missingValue.Mismatches); Assert.Empty(missingValue.Disputes);
        Assert.Equal(judged.Gaps + 1, missingValue.Gaps);
        refs[1].Item2.Items.Remove("low:0");
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        Assert.Equal(2, comparer.Judge(fit, actual, [refs[0]]).Gaps);
        refs[0].Item2.Items.Remove("low:0");
        Assert.Equal(2, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items["low:0"] = new() { [30] = 130921.88, [50] = 100 };
        refs[1].Item2.Items["low:0"] = new() { [30] = power, [50] = 65 };
        refs[0].Item2.Stats["pg.used"] = actual.Stats["pg.used"] + 100;
        refs[1].Item2.Stats["pg.used"] = actual.Stats["pg.used"];
        refs[0].Item2.Items["rig:0"] = new() { [1138] = 10 };
        refs[1].Item2.Items["rig:0"] = new() { [1138] = 5 };
        var unrelated = comparer.Judge(fit, actual, refs);
        Assert.Contains(unrelated.Disputes, f => f.Target?.Attribute == 50);
        Assert.Contains(unrelated.Disputes, f => f.Target?.Attribute == 1138);
        Assert.Contains(unrelated.Disputes, f => f.Cluster == "stat pg.used");
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == "low:0");
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            items[module.Index] = module with { State = state };
            Assert.Equal(2, comparer.Judge(fit, actual, refs).Adjudications.Count);
        }
        items[module.Index] = module with { Skills = new HashSet<int> { 3393 } };
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 30);
        items[module.Index] = module;
        var rigs = items.Where(i => i.Path is "rig:0" or "rig:1").ToArray();
        foreach (var rig in rigs) items[rig.Index] = rig with { TypeId = 3534 };
        var unscoped = comparer.Judge(fit, actual, refs);
        Assert.Empty(unscoped.Adjudications);
        Assert.Contains(unscoped.Disputes, f => f.Target?.Attribute == 30);
    }
}
