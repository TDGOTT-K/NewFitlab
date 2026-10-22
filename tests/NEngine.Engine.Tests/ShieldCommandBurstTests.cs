using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ShieldCommandBurstTests
{
    [Theory]
    [InlineData(42529)]
    [InlineData(43555)]
    [InlineData(88261)]
    public void EverySourceAndChargeUsesExistingStateGuardsAndFinalStrength(int type)
    {
        foreach (var charge in new[] { 42694, 42695, 42696 })
        {
            var data = Shared.Data;
            var input = Eft.Parse(data, "[Vulture, Shield self]\n" + data.Name(data.Type(type)) + ", "
                + data.Name(data.Type(charge)) + "\nSmall Remote Shield Booster II\n"
                + "Small Remote Shield Booster II /offline\nSmall Shield Booster II\nSmall Armor Repairer II",
                SkillProfile.AllFive).Fit!;
            var baseline = FitCompiler.Compile(data, input).Evaluate();
            foreach (var state in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active })
            {
                var fit = FitCompiler.Compile(data, input with { Modules = input.Modules
                    .Select(m => m.Rack == Rack.High && m.Index == 0 ? m with { State = state } : m).ToArray() });
                var result = fit.Evaluate();
                Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
                var source = Assert.Single(fit.Items, i => i.Path == "high:0");
                var edges = fit.Edges.Where(e => e.EffectId == 6733).ToArray();
                Assert.Equal(state == ModuleState.Active ? charge == 42695 ? 4 : charge == 42696 ? 1 : 6 : 0,
                    edges.Length);
                Assert.Equal(edges.Length, edges.Select(e => e.Target).Distinct().Count());
                Assert.All(edges, e =>
                {
                    Assert.Equal((source.Index, 2469, ModifierOperation.PostPercent, true),
                        (e.SourceItem, e.Source.Attribute, e.Operation, e.Penalized));
                    var target = fit.Items[e.Target.Item];
                    Assert.True(charge == 42694 ? target.Kind == ItemKind.Module
                        && e.Target.Attribute is 6 or 73 && (target.Skills.Contains(3416)
                            || target.Skills.Contains(3422) || target.Skills.Contains(24571))
                        : target.Kind == ItemKind.Hull && (charge == 42695
                            ? e.Target.Attribute is >= 271 and <= 274 : e.Target.Attribute == 263));
                });
                if (state >= ModuleState.Online)
                    Assert.Equal(baseline.Attribute("high:0", 2469), result.Attribute("high:0", 2469));
            }
        }
    }

    [Fact]
    public void UnloadedAndMultipleSourcesStayOutsideTheBoundedHandler()
    {
        var source = new FitModule(Rack.High, 0, 42529, ModuleState.Active, 42696);
        var input = new FitInput(22446, [source], [], [], [], SkillProfile.AllFive);
        Assert.Single(FitCompiler.Compile(Shared.Data, input).Edges, e => e.EffectId == 6733);
        foreach (var modules in new FitModule[][] { [source with { ChargeTypeId = null }],
                     [source with { ChargeTypeId = 42832 }],
                     [source, source with { Index = 1 }],
                     [source, new(Rack.High, 1, 42526, ModuleState.Active, 42832)] })
            Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, input with { Modules = modules }).Edges,
                e => e.EffectId == 6733);
        Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, input with { HullTypeId = 587 }).Edges,
            e => e.EffectId == 6733);
    }

    [Fact]
    public void ExistingAttributeGuardsMatchStaticSnapshotsWithoutGrantingRuntimeAdmission()
    {
        var module = new FitModule(Rack.High, 0, 43555, ModuleState.Online, 42696);
        var input = new FitInput(22446, [module], [], [], [], SkillProfile.AllFive);
        var fit = FitCompiler.Compile(Shared.Data, input, null, runtimeStates: true);
        var source = fit.Items.Single(i => i.Path == "high:0");
        var hull = fit.Items.Single(i => i.Path == "ship");
        var state = new AttributeState(fit.Program!); fit.InitializeGuards(state);
        foreach (var actual in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active })
        {
            state.SetGuard(source.Index * 3, actual >= ModuleState.Online);
            state.SetGuard(source.Index * 3 + 1, actual >= ModuleState.Active); state.Settle();
            var expected = FitCompiler.Compile(Shared.Data, input with
                { Modules = [module with { State = actual }] }).Evaluate();
            Assert.Equal(expected.Attribute("ship", 263), state.Get(fit.Slots[new(hull.Index, 263)]));
        }
    }

    [Fact]
    public void PartialHandlerRetainsAllThreeWeightedResidualsAndIndependentSourceEffects()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6733);
        Assert.Equal((EffectCoverageCategory.Handler, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 42529, 43555, 88261 }, entry.TypeIds);
        Assert.Contains("all three weighted references remain", entry.Reason);
        Assert.Contains("unimplemented", entry.Reason);
        foreach (var id in new[] { 6737, 6777, 5573 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }
}
