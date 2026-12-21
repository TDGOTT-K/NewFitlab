using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class CapitalTravelComparerTests
{
    [Theory]
    [InlineData("networked", ModuleState.Active, 104, 75)]
    [InlineData("networked", ModuleState.Online, 104, -25)]
    [InlineData("networked", ModuleState.Offline, 104, -25)]
    [InlineData("triage", ModuleState.Active, 1973, 1)]
    [InlineData("triage", ModuleState.Online, 1973, 0)]
    [InlineData("triage", ModuleState.Active, 104, 100)]
    public void OnlyOmittedActiveStatusIsExcludedAndLegacyStillJudges(string module, ModuleState state,
        int attribute, double expected)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/guidance-source-" + module + "-active.json"));
        var input = CaseFiles.WithStates(Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!,
            c.States, c.DroneActive);
        var fit = FitCompiler.Compile(Shared.Data, input with
        { Modules = input.Modules.Select(m => m.Rack == Rack.High ? m with { State = state } : m).ToArray() });
        var actual = fit.Evaluate();
        var gap = state >= ModuleState.Active && !(module == "triage" && attribute == 104);
        var refs = new[] { "pyfa", "legacy" }.Select(s => (s, new Reference(s,
            new() { ["ship"] = new() { [attribute] = s == "pyfa" && gap ? expected - 1 : expected } },
            new(), []), new Quirks(false, [], [], [], [], null, null, []))).ToArray();
        var comparer = new Comparer(Shared.Data, new(1e-9, []), []);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Disputes); Assert.Empty(judged.Mismatches); Assert.Equal(gap ? 1 : 0, judged.Gaps);
        ((List<Edge>)fit.Edges).RemoveAll(e => e.EffectId is 6567 or 6581);
        Assert.Equal(gap ? 1 : 0, comparer.Judge(fit, actual, refs).Gaps);
        actual.Items["ship"][attribute] += 1;
        Assert.Single(comparer.Judge(fit, actual, refs).Mismatches);
    }
}
