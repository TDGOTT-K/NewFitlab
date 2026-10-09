using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class EnergyComparerTests
{
    [Theory]
    [InlineData(13001, ModuleState.Online, false)]
    [InlineData(13001, ModuleState.Active, true)]
    [InlineData(13001, ModuleState.Overload, true)]
    [InlineData(13003, ModuleState.Active, false)]
    public void OnlyPyfaActiveNosCostIsExcludedAndCanonicalCostStillFails(int type, ModuleState state, bool gap)
    {
        var fit = FitCompiler.Compile(Shared.Data, new FitInput(587,
            [new(Rack.High, 0, type, state)], [], [], [], SkillProfile.AllFive));
        var actual = fit.Evaluate();
        var cost = actual.Items["high:0"][6];
        var quirks = new Quirks(false, [], [], [], [], null, null, []);
        var refs = new[] { "pyfa", "legacy" }.Select(s => (s, new Reference(s,
            new() { ["high:0"] = new() { [6] = s == "pyfa" && gap ? -10 : cost, [73] = 123 } },
            new() { ["cap.capacity"] = 1 }, []), quirks)).ToArray();
        var comparer = new Comparer(Shared.Data, new(1e-9, []), []);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Equal(gap ? 1 : 0, judged.Gaps);
        Assert.Empty(judged.Disputes);
        Assert.Equal(2, judged.Mismatches.Count); // Duration and capacitor statistic remain compared.
        actual.Items["high:0"][6] = cost + 1;
        Assert.Equal(3, comparer.Judge(fit, actual, refs).Mismatches.Count);
    }
}
