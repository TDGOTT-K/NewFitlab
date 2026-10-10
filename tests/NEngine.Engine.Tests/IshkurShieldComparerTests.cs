using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class IshkurShieldComparerTests
{
    [Fact]
    public void CapturedShieldDecisionKeepsErrorsGapsAndOtherHpVisible()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-12042.json"));
        var input = Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!;
        var fit = FitCompiler.Compile(Shared.Data, input); var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, c.Id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), [462, 586, 673, 675]);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes); Assert.Equal(4, judged.Adjudications.Count);
        Assert.Equal(4, judged.Agreement["legacy"].Total - judged.Agreement["legacy"].Agree);
        Assert.Contains("pyfa=112.5 legacy=137.5", judged.Adjudications[0].Detail);
        Assert.All(fit.Edges.Where(e => e.EffectId == 4898), e =>
            Assert.Equal(NEngine.Kernel.Attributes.ModifierOperation.PostPercent, e.Operation));
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 4898);
        Assert.Equal(4, comparer.Judge(fit, actual, refs).Adjudications.Count);
        const string path = "drone:0";
        actual.Items[path][263] = 137.5;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 263);
        actual.Items[path][263] = 112.5;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs[path]; outputs.Remove(path);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 263);
        outputs[path] = output;
        actual.Items[path].Remove(263);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 263);
        actual.Items[path][263] = 112.5;
        foreach (var hp in new[] { 265, 9 })
        {
            Assert.Equal(refs[0].Item2.Items[path][hp], actual.Items[path][hp]);
            actual.Items[path][hp] += 1;
            Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == hp);
            actual.Items[path][hp] -= 1;
        }
        refs[0].Item2.Items[path].Remove(263);
        var missing = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps + 1, missing.Gaps); Assert.Empty(missing.Mismatches); Assert.Empty(missing.Disputes);
        Assert.Contains("missing pyfa", missing.Adjudications[0].Detail);
        refs[1].Item2.Items[path].Remove(263);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[0].Item2.Items.Remove(path);
        Assert.Equal(judged.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        Assert.Equal(4, comparer.Judge(fit, actual, [refs[1]]).Gaps);
        Assert.Equal(4, comparer.Judge(fit, actual, []).Gaps);
        var items = Assert.IsType<List<FitItem>>(fit.Items); var drone = items.Single(i => i.Path == path);
        foreach (var state in Enum.GetValues<ModuleState>())
        {
            items[drone.Index] = drone with { State = state };
            Assert.Equal(4, comparer.Judge(fit, actual, refs).Adjudications.Count);
        }
        items[drone.Index] = drone with { Skills = new HashSet<int>() };
        Assert.Equal(3, comparer.Judge(fit, actual, refs).Adjudications.Count);
        items[drone.Index] = drone;
        items[1] = items[1] with { TypeId = 587 };
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
    }
    [Theory]
    [InlineData(1, 82.5)]
    [InlineData(2, 90)]
    [InlineData(5, 112.5)]
    public void ShieldPercentageUsesTrainedHullBonusAndIndependentDurability(int level, double shield)
    {
        var input = Eft.Parse(Shared.Data, "[Ishkur, control]\n\nHobgoblin II x1", SkillProfile.AllFive).Fit!;
        input = input with { Skills = new SkillProfile(new Dictionary<int, int> { [3328] = level }, 5) };
        var stowed = FitCompiler.Compile(Shared.Data, input).Evaluate();
        Assert.Equal(shield, stowed.Items["drone:0"][263]);
        var deployed = FitCompiler.Compile(Shared.Data, input with { Drones = [new(0, 2456, 1, 1)] }).Evaluate();
        Assert.Equal(shield, deployed.Items["drone:0"][263]);
        Assert.Equal(stowed.Items["drone:0"][265], deployed.Items["drone:0"][265]);
    }
}
