using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(FitPerformanceCollection))]
public sealed class MiningDroneYieldTests
{
    [Fact]
    public void AdoptedSourceYieldsMatchActualPyfaCapturesIncludingRookieDisagreement()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var files = Directory.GetFiles(Path.Combine(root, "cases/fits"), "inventory-mining-drone-*.json");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var c = CaseFiles.ReadCase(file);
            var input = Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!;
            var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(input, c.States, c.DroneActive));
            Assert.Empty(fit.Issues);
            var expected = CaseFiles.ReadReference(root, "pyfa", c.Id)!;
            var actual = fit.Evaluate();
            Assert.Equal(expected.Items["drone:0"][77], actual.Items["drone:0"][77], precision: 9);
        }
    }
}
