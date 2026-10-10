using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class AncillaryArmorComparerTests
{
    [Theory]
    [InlineData("kb-11957", "high:3", 290, 870)]
    [InlineData("kb-17732", "high:7", 290, 870)]
    [InlineData("kb-625", "high:4", 60.125, 60.125)]
    public void CapturedSourceMeaningRetainsRawEvidenceAndCountsMissingAuthority(
        string id, string path, double pyfa, double legacy)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        Assert.Equal(pyfa, refs[0].Item2.Items[path][84]); Assert.Equal(legacy, refs[1].Item2.Items[path][84]);
        var carriers = Shared.Data.Effects.ToArray().SelectMany(e => Shared.Data.Modifiers(e).ToArray())
            .Where(m => m.Operation == 0 && m.ModifyingAttributeId == 280
                && m.Func == ModifierFunc.ItemModifier && m.Domain == ModifierDomain.Ship)
            .Select(m => m.ModifiedAttributeId).ToHashSet();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), carriers);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        if (pyfa == legacy) { Assert.Empty(judged.Adjudications); return; }
        var detail = Assert.Single(judged.Adjudications).Detail;
        Assert.Contains("pyfa=290 legacy=870", detail); Assert.Contains("not a fueled payload verdict", detail);
        Assert.Equal(1, judged.Agreement["legacy"].Total - judged.Agreement["legacy"].Agree);
        var overloaded = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!,
            new Dictionary<string, string> { [path] = "overload" }, c.DroneActive));
        var heated = overloaded.Evaluate();
        var tainted = refs.Select(r => r.Item1 == "pyfa"
            ? (r.Item1, r.Item2, r.Item3 with { DifferentEffects = [.. r.Item3.DifferentEffects, 3200] }) : r)
            .ToArray();
        refs[0].Item2.Items[path].Remove(84);
        var absentGaps = comparer.Judge(overloaded, heated, tainted).Gaps;
        refs[0].Item2.Items[path][84] = pyfa;
        Assert.Equal(absentGaps, comparer.Judge(overloaded, heated, tainted).Gaps);
        actual.Items[path][84] = legacy;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 84);
        actual.Items[path][84] = pyfa;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs[path]; outputs.Remove(path);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 84);
        outputs[path] = output;
        actual.Items[path][73] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 73);
        actual.Items[path][73] -= 1;
        refs[0].Item2.Items[path].Remove(84);
        var missing = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps + 1, missing.Gaps); Assert.Empty(missing.Mismatches); Assert.Empty(missing.Disputes);
        Assert.Contains("missing pyfa", Assert.Single(missing.Adjudications).Detail);
        Assert.Equal(1, comparer.Judge(fit, actual, [refs[1]]).Gaps);
        refs[1].Item2.Items[path].Remove(84);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items[path][84] = pyfa; refs[1].Item2.Items[path][84] = legacy;
        refs[0].Item2.Items.Remove(path);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items[path] = new() { [84] = pyfa };
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == path);
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            items[module.Index] = module with { State = state };
            Assert.Single(comparer.Judge(fit, actual, refs).Adjudications);
        }
        foreach (var outside in new[] { module with { Other = -1 }, module with { GroupId = 62 },
            module with { TypeId = items.First(i => i.Kind == ItemKind.Module && i.GroupId != 1698).TypeId } })
        {
            items[module.Index] = outside;
            var ordinary = comparer.Judge(fit, actual, refs);
            Assert.Empty(ordinary.Adjudications);
            if (outside.TypeId == module.TypeId)
                Assert.Contains(ordinary.Disputes, f => f.Target?.Attribute == 84);
        }
        items[module.Index] = module;
        var charge = items[module.Other]; items[charge.Index] = charge with { GroupId = 87 };
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
    }
}
