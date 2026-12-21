using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class InterdictionFieldTests
{
    [Fact]
    public void ParentOwnHullEdgesConsumeFinalSourceWithoutReplacingIndependentModifiers()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 3380);
        Assert.Equal((EffectCoverageCategory.Handler, EffectCoverageStatus.Implemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 4248, 28654, 37608, 37610, 37611, 37612, 37613, 85035 }, entry.TypeIds);
        foreach (var type in entry.TypeIds)
        foreach (var script in new int?[] { null, 29003, 45010 })
        {
            var module = new FitModule(Rack.High, 0, type, ModuleState.Online, script);
            Assert.True(Shared.Data.TryGetTypeAttribute(Shared.Data.Type(type), 554, out var bonus));
            var fit = new FitInput(12021, [module], [], [], [], SkillProfile.AllFive);
            var baseline = FitCompiler.Compile(Shared.Data, fit, [854]);
            foreach (var state in Enum.GetValues<ModuleState>())
            {
                var compiled = FitCompiler.Compile(Shared.Data, fit with
                    { Modules = [module with { State = state }] }, [854]);
                var result = compiled.Evaluate();
                Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
                var live = state >= ModuleState.Active;
                var edges = compiled.Edges.Where(e => e.EffectId == 3380).ToArray();
                Assert.Equal(live ? 2 : 0, edges.Length);
                Assert.Equal(script.HasValue && state >= ModuleState.Online ? 0 : bonus,
                    result.Attribute("high:0", 554));
                Assert.Equal(baseline.Evaluate().Attribute("ship", 552)
                    * (live ? 1 + result.Attribute("high:0", 554) / 100 : 1), result.Attribute("ship", 552), 10);
                Assert.Equal(live ? result.Attribute("high:0", 854) : 0, result.Attribute("ship", 854));
                if (state >= ModuleState.Online) Assert.All(baseline.Edges, e => Assert.Contains(e, compiled.Edges));
                if (!live) continue;
                Assert.All(edges, e => Assert.Equal((FitItems.Hull, 2), (e.Target.Item, e.Source.Item)));
                Assert.Equal(new[] { (554, 552, ModifierOperation.PostPercent, (bool?)true),
                    (854, 854, ModifierOperation.PostAssign, (bool?)false) },
                    edges.Select(e => (e.Source.Attribute, e.Target.Attribute, e.Operation, e.Penalized)));
            }
        }
    }
}
