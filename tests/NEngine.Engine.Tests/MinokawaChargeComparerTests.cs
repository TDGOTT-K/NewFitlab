using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class MinokawaChargeComparerTests
{
    [Theory]
    [InlineData("online")]
    [InlineData("active")]
    public void CapturedChargeRetainsEvidenceAuthorityFailuresAndBoundedSelection(string state)
    {
        const string PathKey = "high:0/charge";
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var id = "inventory-ancillary-shield-41483-loaded-" + state;
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, c.Skills).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
        {
            var r = CaseFiles.ReadReference(root, s, id)!;
            return (s, r with { Items = new() { [PathKey] = r.Items[PathKey] }, Stats = [] },
                CaseFiles.ReadQuirks(root, s));
        }).ToArray();
        Assert.Equal(6400, refs[0].Item2.Items[PathKey][67]);
        Assert.Equal(3200, refs[1].Item2.Items[PathKey][67]);
        Assert.Equal(6400, actual.Items[PathKey][67]);
        Assert.Contains(fit.Edges, e => e.EffectId == 12835 && e.Target.Attribute == 67);
        Assert.DoesNotContain(fit.Edges, e => e.EffectId == 6652);
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes); Assert.Equal(0, judged.Gaps);
        var detail = Assert.Single(judged.Adjudications).Detail;
        Assert.Contains("pyfa=6400 legacy=3200", detail); Assert.Contains("#574 authority=pyfa", detail);
        Assert.Equal(1, judged.Agreement["legacy"].Total - judged.Agreement["legacy"].Agree);
        var tainted = refs.Select(r => r.Item1 == "pyfa"
            ? (r.Item1, r.Item2, r.Item3 with { DifferentEffects = [.. r.Item3.DifferentEffects, 12835] }) : r)
            .ToArray();
        Assert.Equal(1, comparer.Judge(fit, actual, tainted).Gaps);
        refs[0].Item2.DataMismatch.Add((41489, 67));
        Assert.Equal(1, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.DataMismatch.Clear();
        Assert.Equal(1, comparer.Judge(fit, actual, []).Gaps);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 12835);
        actual.Items[PathKey][67] = 3200;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 67);
        actual.Items[PathKey].Remove(67);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 67);
        actual.Items[PathKey][67] = 6400;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs[PathKey]; outputs.Remove(PathKey);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 67);
        outputs[PathKey] = output;
        Assert.Equal(1, comparer.Judge(fit, actual, [refs[1]]).Gaps);
        refs[0].Item2.Items[PathKey].Remove(67);
        var missing = comparer.Judge(fit, actual, refs);
        Assert.Equal(1, missing.Gaps); Assert.Empty(missing.Mismatches); Assert.Empty(missing.Disputes);
        Assert.Contains("missing pyfa", Assert.Single(missing.Adjudications).Detail);
        refs[1].Item2.Items[PathKey].Remove(67);
        Assert.Equal(1, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items.Remove(PathKey);
        Assert.Equal(1, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items[PathKey] = new() { [67] = 6400, [317] = 1 };
        refs[1].Item2.Items[PathKey] = new() { [67] = 3200, [317] = 2 };
        Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 317);
        refs[1].Item2.Items[PathKey][317] = 1; actual.Items[PathKey][317] = 2;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 317);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == "high:0"); var charge = items[module.Other];
        var hull = items.Single(i => i.Kind == ItemKind.Hull);
        var skill = items.Single(i => i.Kind == ItemKind.Skill && i.TypeId == 24312);
        foreach (var outside in new[] { hull with { TypeId = 37606 }, skill with { SkillLevel = 4 },
            module with { TypeId = 41482 }, module with { Other = -1 },
            module with { State = ModuleState.Offline }, module with { State = ModuleState.Overload },
            charge with { TypeId = 11289 }, charge with { GroupId = 916 }, charge with { Other = -1 } })
        {
            var original = items[outside.Index]; items[outside.Index] = outside;
            Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
            if (outside.TypeId == original.TypeId)
                Assert.Contains(comparer.Judge(fit, actual, refs).Disputes, f => f.Target?.Attribute == 67);
            items[outside.Index] = original;
        }
        Assert.Single(comparer.Judge(fit, actual, refs).Adjudications);
    }
}
