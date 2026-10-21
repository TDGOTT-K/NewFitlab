using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ExpeditionBurstTests
{
    // Rule regressions against the inspected receiver declarations, not captured numerical answers.
    [Theory]
    [InlineData(89608)]
    [InlineData(89615)]
    [InlineData(89616)]
    public void ColdSourceUsesFinalStrengthAndNativeLocationSelectors(int type)
    {
        foreach (var charge in new[] { 89612, 89613, 89614 })
        {
            var input = Input(type, charge);
            var compiled = FitCompiler.Compile(Shared.Data, input);
            var online = FitCompiler.Compile(Shared.Data, input with
                { Modules = input.Modules.Select(m => m.Index == 0 && m.Rack == Rack.High
                    ? m with { State = ModuleState.Online } : m).ToArray() });
            Assert.DoesNotContain(compiled.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.DoesNotContain(online.Edges, e => e.EffectId == 6735);
            var result = compiled.Evaluate();
            var baseline = online.Evaluate();
            var edges = compiled.Edges.Where(e => e.EffectId == 6735).ToArray();
            (string, int)[] expected = charge switch
            {
                89612 => [("high:1", 6118), ("med:0", 1909), ("med:1", 1909)],
                89613 => [("ship", 5796), ("high:2", 54), ("high:3", 54), ("med:0", 54), ("med:1", 54)],
                _ => [("high:1", 6119), ("high:2", 73)],
            };
            Assert.Equal(expected.Order(), edges.Select(e =>
                (compiled.Items[e.Target.Item].Path!, e.Target.Attribute)).Order());
            foreach (var edge in edges)
            {
                Assert.Equal("high:0", compiled.Items[edge.SourceItem].Path);
                Assert.Null(edge.Formula);
                Assert.Null(edge.Penalized); // StackingRules and target SDE metadata decide.
                var path = compiled.Items[edge.Target.Item].Path!;
                var value = result.Attribute("high:0", edge.Source.Attribute);
                var before = baseline.Attribute(path, edge.Target.Attribute);
                Assert.Equal(edge.Target.Attribute == 1909 ? ModifierOperation.ModAdd
                    : ModifierOperation.PostPercent, edge.Operation);
                Assert.Equal(edge.Operation == ModifierOperation.ModAdd ? before + value
                    : before * (1 + value / 100), result.Attribute(path, edge.Target.Attribute), 9);
            }
            foreach (var attribute in new[] { 6, 54, 73, 2469, 2471, 2473, 2535, 2537 })
                Assert.Equal(baseline.Attribute("high:0", attribute), result.Attribute("high:0", attribute));
        }
    }

    [Fact]
    public void InactiveUnloadedMultipleSourcesRemainOutsideTheReceiverSlice()
    {
        var input = Input(89608, 89613);
        foreach (var source in new[] { input.Modules[0] with { State = ModuleState.Offline },
                     input.Modules[0] with { State = ModuleState.Overload },
                     input.Modules[0] with { ChargeTypeId = null } })
            Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, input with
                { Modules = [source, .. input.Modules.Skip(1)] }).Edges, e => e.EffectId == 6735);
        foreach (var extra in new[] { input.Modules[0] with { Index = 4 },
                     new(Rack.High, 4, 42527, ModuleState.Active, 42835) })
            Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, input with
                { Modules = [.. input.Modules, extra] }).Edges, e => e.EffectId == 6735);
    }

    [Theory]
    [InlineData(89612, "high:1", 6118, 2469)]
    [InlineData(89612, "med:1", 1909, 2471)]
    [InlineData(89613, "ship", 5796, 2469)]
    [InlineData(89613, "high:3", 54, 2469)]
    [InlineData(89614, "high:1", 6119, 2469)]
    [InlineData(89614, "high:2", 73, 2471)]
    public void FinalOperandsExplainAndSettleThroughExistingGuards(int charge, string path, int attr, int operand)
    {
        var input = Input(89615, charge);
        var fit = FitCompiler.Compile(Shared.Data, input with { Modules =
            [input.Modules[0] with { State = ModuleState.Online }, .. input.Modules.Skip(1)] },
            null, runtimeStates: true);
        var source = fit.Items.Single(i => i.Path == "high:0");
        var attributes = new AttributeState(fit.Program!); fit.InitializeGuards(attributes);
        foreach (var state in new[] { ModuleState.Active, ModuleState.Online, ModuleState.Offline,
                     ModuleState.Online, ModuleState.Active })
        {
            var current = FitCompiler.Compile(Shared.Data, input with
                { Modules = [input.Modules[0] with { State = state }, .. input.Modules.Skip(1)] }).Evaluate();
            attributes.SetGuard(source.Index * 3, state >= ModuleState.Online);
            attributes.SetGuard(source.Index * 3 + 1, state >= ModuleState.Active); attributes.Settle();
            var target = fit.Items.Single(i => i.Path == path);
            var expected = current.Items[path].TryGetValue(attr, out var value)
                ? value : Shared.Data.Attribute(attr).DefaultValue;
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected),
                BitConverter.DoubleToInt64Bits(attributes.Get(fit.Slots[new(target.Index, attr)])));
        }
        var active = FitCompiler.Compile(Shared.Data, input); var result = active.Evaluate();
        using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        ExplainTrace.Write(active, result, $"{path}:{attr}", writer);
        Assert.Contains("effect=6735 (", writer.ToString());
        Assert.Contains($"read=high:0:{operand}", writer.ToString());
        Assert.Contains("matches final bits=True", writer.ToString());
    }

    private static FitInput Input(int type, int charge) => new(89808,
        [new(Rack.High, 0, type, ModuleState.Active, charge),
         new(Rack.High, 1, 17938, ModuleState.Offline), new(Rack.High, 2, 25861, ModuleState.Online),
         new(Rack.High, 3, 26983, ModuleState.Online), new(Rack.Med, 0, 22177, ModuleState.Online),
         new(Rack.Med, 1, 30832, ModuleState.Offline)], [], [], [], SkillProfile.AllFive);
}
