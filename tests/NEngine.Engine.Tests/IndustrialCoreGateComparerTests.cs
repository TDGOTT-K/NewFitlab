using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class IndustrialCoreGateComparerTests
{
    [Theory]
    [InlineData("41030", "active", "deployed")]
    [InlineData("41030", "active", "stowed")]
    [InlineData("43681", "active", "deployed")]
    [InlineData("43681", "active", "stowed")]
    [InlineData("41030", "online", "deployed")]
    [InlineData("43681", "online", "deployed")]
    public void OnlyCapturedEnabledGateChannelIsAdopted(string drone, string state, string deployment)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var id = $"inventory-mining-drone-rorqual-{drone}-core-{state}-{deployment}";
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate(); var active = state == "active";
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        Assert.Equal(0, refs[0].Item2.Items["ship"][1973]);
        Assert.Equal(active ? 1 : 0, refs[1].Item2.Items["ship"][1973]);
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 4575);
        var carriers = new HashSet<int>();
        foreach (var effect in Shared.Data.Effects)
            foreach (var m in Shared.Data.Modifiers(effect))
                if (m.Operation == 0 && m.ModifyingAttributeId == 280 && m.Func == ModifierFunc.ItemModifier
                    && m.Domain == ModifierDomain.Ship) carriers.Add(m.ModifiedAttributeId);
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), carriers);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches); Assert.Empty(judged.Disputes);
        actual.Items["ship"][1973] = active ? 0 : 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 1973);
        if (!active) return;
        refs[1].Item2.Items["ship"].Remove(1973);
        var gap = comparer.Judge(fit, actual, refs);
        Assert.Equal(judged.Gaps, gap.Gaps); Assert.Empty(gap.Mismatches); Assert.Empty(gap.Disputes);
        actual.Items["ship"][104] += 1;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 104);
        var items = Assert.IsType<List<FitItem>>(fit.Items); var module = items.Single(i => i.Path == "high:0");
        items[module.Index] = module with { State = ModuleState.Offline };
        Assert.DoesNotContain(ReferenceExclusions.For("pyfa", fit, Shared.Data).Attributes,
            a => a.Attribute == 1973);
    }
}
