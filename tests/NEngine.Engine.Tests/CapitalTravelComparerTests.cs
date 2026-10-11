using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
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
    [InlineData("networked", ModuleState.Overload, 104, -25)]
    [InlineData("triage", ModuleState.Overload, 1973, 0)]
    [InlineData("triage", ModuleState.Offline, 1973, 0)]
    [InlineData("networked", ModuleState.Active, 104, 75, "missing")]
    [InlineData("triage", ModuleState.Active, 1973, 1, "missing")]
    [InlineData("networked", ModuleState.Active, 104, 75, "source")]
    [InlineData("triage", ModuleState.Active, 1973, 1, "source")]
    [InlineData("networked", ModuleState.Active, 104, 75, "target")]
    [InlineData("triage", ModuleState.Active, 1973, 1, "target")]
    [InlineData("networked", ModuleState.Active, 104, 75, "operation")]
    [InlineData("triage", ModuleState.Active, 1973, 1, "operation")]
    public void OnlyOmittedActiveStatusIsExcludedAndLegacyStillJudges(string module, ModuleState state,
        int attribute, double expected, string defect = "none")
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/guidance-source-" + module + "-active.json"));
        var input = CaseFiles.WithStates(Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!,
            c.States, c.DroneActive);
        var fit = FitCompiler.Compile(Shared.Data, input with
        { Modules = input.Modules.Select(m => m.Rack == Rack.High ? m with { State = state } : m).ToArray() });
        var actual = fit.Evaluate();
        if (defect != "none")
        {
            var edges = Assert.IsType<List<Edge>>(fit.Edges);
            var index = edges.FindIndex(e => e.EffectId == (module == "networked" ? 6567 : 6581)
                && e.Target.Attribute == attribute);
            Assert.True(index >= 0);
            var edge = edges[index];
            if (defect == "missing") edges.RemoveAt(index);
            else edges[index] = defect switch
            {
                "source" => edge with { Source = new(edge.Source.Item, 852) },
                "target" => edge with { Target = new(edge.Target.Item, 600) },
                _ => edge with { Operation = ModifierOperation.PostMultiply },
            };
        }
        var gap = state == ModuleState.Active && !(module == "triage" && attribute == 104);
        var refs = new[] { "pyfa", "legacy" }.Select(s => (s, new Reference(s,
            new() { ["ship"] = new() { [attribute] = s == "pyfa" && gap ? expected - 1 : expected } },
            new(), []), new Quirks(false, [], [], [], [], null, null, []))).ToArray();
        var comparer = new Comparer(Shared.Data, new(1e-9, []), []);
        var judged = comparer.Judge(fit, actual, refs);
        Assert.Empty(judged.Disputes); Assert.Empty(judged.Mismatches); Assert.Equal(gap ? 1 : 0, judged.Gaps);
        actual.Items["ship"][attribute] += 1;
        var wrong = comparer.Judge(fit, actual, refs);
        Assert.Single(wrong.Mismatches); Assert.Empty(wrong.Disputes);
    }
}
