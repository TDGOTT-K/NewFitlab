using NEngine.Dogma.Fit;
using NEngine.Check;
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
    public void UnsupportedSourceContextsAndExpeditionUseSeparateReceiverPaths()
    {
        Assert.DoesNotContain(Compile(42527, null, ModuleState.Active).Edges, e => e.EffectId == 6735);
        var overloaded = Compile(42527, 42835, ModuleState.Overload);
        Assert.Contains(overloaded.Issues, i => i.Code == "MODULE_STATE_UNSUPPORTED");
        Assert.DoesNotContain(overloaded.Items, i => i.Path == "high:0" || i.Kind == ItemKind.Charge);
        foreach (var (type, charge) in new[] { (89608, 89612), (89615, 89613), (89616, 89614) })
            Assert.DoesNotContain(Compile(type, charge, ModuleState.Active).Edges,
                e => e.EffectId == 6735 && e.Target.Attribute is 564 or 76 or 2112 or 2113);
        var source = new FitModule(Rack.High, 0, 42527, ModuleState.Active, 42835);
        var multiple = new FitInput(24700, [source, source with { Index = 1 }], [], [], [], SkillProfile.AllFive);
        var fit = FitCompiler.Compile(Shared.Data, multiple);
        Assert.Equal(2, fit.Items.Count(i => i.Kind == ItemKind.Module && i.GroupId == 1770));
        Assert.DoesNotContain(fit.Edges, e => e.EffectId == 6735);
        Assert.DoesNotContain(Compile(42527, 42835, ModuleState.Active, hull: 35832).Edges,
            e => e.EffectId == 6735);
    }

    [Theory]
    [InlineData(42835)]
    [InlineData(42836)]
    [InlineData(42837)]
    public void ExistingAttributeGuardsSettleReceiversAndPreserveSourceExplanations(int charge)
    {
        var module = new FitModule(Rack.High, 0, 43554, ModuleState.Online, charge);
        var input = new FitInput(22446, [module, new(Rack.Med, 0, 2559, ModuleState.Offline)],
            [], [], [], SkillProfile.AllFive);
        var guarded = FitCompiler.Compile(Shared.Data, input, null, runtimeStates: true);
        var source = guarded.Items.Single(i => i.Path == "high:0");
        var state = new AttributeState(guarded.Program!); guarded.InitializeGuards(state);
        var receivers = guarded.Edges.Where(e => e.EffectId == 6735).Select(e => e.Target).ToArray();
        Assert.NotEmpty(receivers);
        foreach (var actual in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active,
                     ModuleState.Online, ModuleState.Offline })
        {
            state.SetGuard(source.Index * 3, actual >= ModuleState.Online);
            state.SetGuard(source.Index * 3 + 1, actual >= ModuleState.Active); state.Settle();
            var fit = FitCompiler.Compile(Shared.Data, input with { Modules =
                [module with { State = actual }, input.Modules[1]] });
            var result = fit.Evaluate();
            foreach (var target in receivers)
                Assert.Equal(BitConverter.DoubleToInt64Bits(result.Attribute(
                    guarded.Items[target.Item].Path!, target.Attribute)),
                    BitConverter.DoubleToInt64Bits(state.Get(guarded.Slots[target])));
            if (actual != ModuleState.Active) continue;
            foreach (var edge in fit.Edges.Where(e => e.EffectId == 6735))
            {
                using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
                ExplainTrace.Write(fit, result, $"{fit.Items[edge.Target.Item].Path}:{edge.Target.Attribute}", writer);
                var text = writer.ToString();
                Assert.Contains("effect=6735 (", text);
                Assert.Contains($"high:0:{edge.Source.Attribute}", text);
                Assert.Contains("operation=PostPercent", text);
                Assert.Contains("matches final bits=True", text);
            }
        }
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
