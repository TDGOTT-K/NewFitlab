using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class CapitalAgilityComparerTests
{
    [Theory]
    [InlineData("ehe-revelation-compact-active", "none")]
    [InlineData("inventory-mining-drone-41030-deployed", "none")] [InlineData("kb-11567", "none")]
    [InlineData("kb-11567", "missing")] [InlineData("kb-11567", "target")]
    [InlineData("kb-11567", "no-skill")] [InlineData("kb-11567", "no-hull-chain")]
    public void LegacyJudgesCarrierAndDownstreamComparisonsRemain(string id, string defect)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        var scoped = !defect.StartsWith("no-", StringComparison.Ordinal);
        if (!scoped)
        {
            var items = Assert.IsType<List<FitItem>>(fit.Items);
            var index = items.FindIndex(i => defect == "no-skill" ? i.TypeId == 20533 : i.Kind == ItemKind.Hull);
            items[index] = items[index] with { TypeId = 587 };
        }
        else if (defect != "none")
        {
            var edges = Assert.IsType<List<Edge>>(fit.Edges);
            var index = edges.FindIndex(e => e.EffectId == 1616);
            var edge = edges[index];
            if (defect == "missing") edges.RemoveAt(index);
            else edges[index] = edge with { Target = new(edge.Target.Item, 600) };
        }
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Mismatches);
        Assert.Equal(scoped ? 0 : 1, judged.Disputes.Count(f => f.Target?.Attribute == 874));
        foreach (var attribute in new[] { 874, 70 }) actual.Items["ship"][attribute] *= 2;
        ((Dictionary<string, double>)actual.Stats)["align_s"] *= 2;
        var wrong = comparer.Judge(fit, actual, refs);
        Assert.Equal(scoped ? 1 : 0, wrong.Mismatches.Count(f => f.Target?.Attribute == 874));
        Assert.Contains(wrong.Mismatches, f => f.Target?.Attribute == 70);
        Assert.Contains(wrong.Mismatches, f => f.Cluster == "stat align_s");
        refs[1].Item2.Items["ship"].Remove(874);
        var missingLegacy = comparer.Judge(fit, actual, refs);
        Assert.DoesNotContain(missingLegacy.Mismatches, f => scoped && f.Target?.Attribute == 874);
        Assert.Equal(judged.Gaps, missingLegacy.Gaps);
    }
}
