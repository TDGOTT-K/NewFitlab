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
        Assert.Contains("cpu.used", exclusions.Stats);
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
}
