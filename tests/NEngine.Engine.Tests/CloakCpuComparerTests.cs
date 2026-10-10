using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CloakCpuComparerTests
{
    [Fact]
    public void LegacyCloakCpuIsScopedAndWrongValuesFail()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-11172.json"));
        var input = Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!;
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(input, c.States, c.DroneActive));
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, c.Id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        var cloak = fit.Items.Single(i => i.Path == "high:1");
        var exclusions = ReferenceExclusions.For("pyfa", fit, Shared.Data);
        Assert.Contains(new ItemAttribute(cloak.Index, 50), exclusions.Attributes);
        Assert.True(ReferenceExclusions.SelectCloakCpuAggregate(fit, Shared.Data, refs,
            CaseFiles.ReadTolerance(root)));
        Assert.Empty(ReferenceExclusions.For("legacy", fit, Shared.Data).Attributes);

        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.DoesNotContain(judged.Disputes, f => f.Target?.Attribute == 50 || f.Cluster == "stat cpu.used");

        actual.Items["high:1"][50] = 1;
        ((Dictionary<string, double>)actual.Stats)["cpu.used"] = 385;
        var wrong = comparer.Judge(fit, actual, refs);
        Assert.Contains(wrong.Mismatches, f => f.Detail.Contains("high:1", StringComparison.Ordinal));
        Assert.Contains(wrong.Mismatches, f => f.Cluster == "stat cpu.used");
    }

    [Fact]
    public void AggregateDisputeNeedsPairedCloakDelta()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-11172.json"));
        var fit = FitCompiler.Compile(Shared.Data, Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!);
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, c.Id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        refs[0].Item2.Stats["cpu.used"] += 1;
        var unrelated = comparer.Judge(fit, fit.Evaluate(), refs);
        Assert.Contains(unrelated.Disputes, f => f.Cluster == "stat cpu.used");

        refs[0].Item2.Stats.Remove("cpu.used");
        var missingLegacy = comparer.Judge(fit, fit.Evaluate(), refs);
        Assert.DoesNotContain(missingLegacy.Mismatches, f => f.Cluster == "stat cpu.used");
        Assert.True(missingLegacy.Gaps > 0);

        refs[0].Item2.Stats["cpu.used"] = 484;
        var lonePyfa = comparer.Judge(fit, fit.Evaluate(), new[] { refs[0] });
        Assert.Contains(lonePyfa.Mismatches, f => f.Cluster == "stat cpu.used");
    }
}
