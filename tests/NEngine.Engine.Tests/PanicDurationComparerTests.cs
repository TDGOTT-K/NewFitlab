using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class PanicDurationComparerTests
{
    [Theory]
    [InlineData("panic-rorqual-offline", "high:0")]
    [InlineData("panic-rorqual-online", "high:0")]
    [InlineData("panic-rorqual-online-hardener", "high:0")]
    [InlineData("kb-28352", "high:3")]
    public void CapturedChannelSurvivesMissingEdgesAndWrongValuesFail(string id, string path)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate(); var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        Assert.Equal(240000, refs[0].Item2.Items[path][2788]); Assert.Equal(360000, refs[1].Item2.Items[path][2788]);
        Assert.Equal(refs[0].Item2.Items[path][2535], refs[1].Item2.Items[path][2535]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 6807);
        var carriers = new HashSet<int>();
        foreach (var effect in Shared.Data.Effects)
            foreach (var m in Shared.Data.Modifiers(effect))
                if (m.Operation == 0 && m.ModifyingAttributeId == 280 && m.Func == ModifierFunc.ItemModifier
                    && m.Domain == ModifierDomain.Ship)
                    carriers.Add(m.ModifiedAttributeId);
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), carriers);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        actual.Items[path][2535] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 2535);
        actual.Items[path][2535] -= 1;
        actual.Items[path][2788] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 2788);
        refs[1].Item2.Items[path].Remove(2788);
        var gap = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps, gap.Gaps); Assert.Empty(gap.Mismatches); Assert.Empty(gap.Disputes);
        var items = Assert.IsType<List<FitItem>>(fit.Items); var module = items.Single(i => i.Path == path);
        var target = new ItemAttribute(module.Index, 2788);
        Assert.Contains(target, ReferenceExclusions.For("pyfa", fit, Shared.Data).Attributes);
        Assert.DoesNotContain(target, ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes);
        items[module.Index] = module with { Skills = new HashSet<int>() };
        Assert.DoesNotContain(target, ReferenceExclusions.For("pyfa", fit, Shared.Data).Attributes);
        items[module.Index] = module;
        var skill = items.Single(i => i.Kind == ItemKind.Skill && i.TypeId == 44067);
        items[skill.Index] = skill with { SkillLevel = 0 };
        Assert.DoesNotContain(target, ReferenceExclusions.For("pyfa", fit, Shared.Data).Attributes);
    }
}
