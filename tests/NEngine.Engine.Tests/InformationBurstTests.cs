using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

// Rule/edge regressions only: not capture-generated answers or a substitute for receiver controls.
public sealed class InformationBurstTests
{
    [Theory]
    [InlineData(42527)]
    [InlineData(43554)]
    [InlineData(92455)]
    public void CompleteChargePackagesUseFinalSourceOperandsAndNativeReceiverSelectors(int type)
    {
        foreach (var charge in new[] { 42835, 42836, 42837 })
        {
            var online = Compile(type, charge, ModuleState.Online);
            var active = Compile(type, charge, ModuleState.Active);
            Assert.DoesNotContain(active.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.NotNull(active.Program);
            var source = Assert.Single(active.Items, i => i.Path == "high:0");
            var edges = active.Edges.Where(e => e.EffectId == 6735).ToArray();
            Assert.Equal(charge == 42836 ? 22 : charge == 42835 ? 2 : 6, edges.Length);
            foreach (var edge in edges)
            {
                Assert.Equal(source.Index, edge.SourceItem);
                Assert.Equal(source.Index, edge.Source.Item);
                Assert.Equal(ModifierOperation.PostPercent, edge.Operation);
                Assert.Null(edge.Formula);
                Assert.Null(edge.Penalized); // Existing native stackability/StackingRules, no exemption.
                var target = active.Items[edge.Target.Item];
                Assert.Contains(edge.Target.Attribute, charge == 42835 ? new[] { 564, 76 }
                    : charge == 42837 ? new[] { 208, 209, 210, 211, 2112, 2113 } : Attributes(target.GroupId));
                Assert.Equal(charge == 42836, target.Kind == ItemKind.Module);
                Assert.Equal(edge.Target.Attribute is 76 or 2112 or 2113 ? 2471 : 2469, edge.Source.Attribute);
            }
            var before = online.Evaluate();
            var after = active.Evaluate();
            Assert.Equal(before.Items["high:0"], after.Items["high:0"]); // No EXTRA source transformation.
            if (charge == 42835)
                foreach (var edge in edges)
                    Assert.Equal(before.Attribute("ship", edge.Target.Attribute)
                        * (1 + after.Attribute("high:0", edge.Source.Attribute) / 100),
                        after.Attribute("ship", edge.Target.Attribute), 9);
            Assert.Contains(active.Edges, e => e.EffectId == 6737 && e.Target.Item == source.Index);
            Assert.Contains(active.Edges, e => e.EffectId == 6778 && e.Target.Item == source.Index);
            foreach (var state in new[] { ModuleState.Offline, ModuleState.Online })
                Assert.DoesNotContain(Compile(type, charge, state).Edges, e => e.EffectId == 6735);
        }
    }

    [Fact]
    public void UnsupportedSourceContextsAndExpeditionKeepTheirExistingNumericalPath()
    {
        Assert.DoesNotContain(Compile(42527, null, ModuleState.Active).Edges, e => e.EffectId == 6735);
        foreach (var (type, charge) in new[] { (89608, 89612), (89615, 89613), (89616, 89614) })
            Assert.DoesNotContain(Compile(type, charge, ModuleState.Active).Edges, e => e.EffectId == 6735);
        var source = new FitModule(Rack.High, 0, 42527, ModuleState.Active, 42835);
        var multiple = new FitInput(24700, [source, source with { Index = 1 }], [], [], [], SkillProfile.AllFive);
        var fit = FitCompiler.Compile(Shared.Data, multiple);
        Assert.Equal(2, fit.Items.Count(i => i.Kind == ItemKind.Module && i.GroupId == 1770));
        Assert.DoesNotContain(fit.Edges, e => e.EffectId == 6735);
        Assert.DoesNotContain(Compile(42527, 42835, ModuleState.Active, hull: 35832).Edges,
            e => e.EffectId == 6735);
    }

    private static CompiledFit Compile(int type, int? charge, ModuleState state, int hull = 24700)
        => FitCompiler.Compile(Shared.Data, new(hull,
        [
            new(Rack.High, 0, type, state, charge),
            new(Rack.Med, 0, 2559, ModuleState.Offline), new(Rack.Med, 1, 1969, ModuleState.Online),
            new(Rack.Med, 2, 2109, ModuleState.Online), new(Rack.Med, 3, 19806, ModuleState.Online),
            new(Rack.Med, 4, 1952, ModuleState.Online), // Nonmatching group is not a buff17 receiver.
        ], [], [], [], SkillProfile.AllFive));

    private static int[] Attributes(int group) => group switch
    {
        201 => [54, 238, 239, 240, 241, 2044], 208 => [54, 309, 566, 2044],
        291 => [54, 349, 351, 547, 596, 767, 847, 848, 2044], 379 => [54, 554, 2044],
        _ => [],
    };
}
