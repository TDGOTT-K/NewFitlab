using NEngine.Data.Export;
using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MiningBurstTests
{
    [Theory]
    [InlineData(42528)]
    [InlineData(43551)]
    [InlineData(92456)]
    public void GenericActivationSelectionPreservesIndependentSourceOperands(int type)
    {
        foreach (var charge in new[] { 42829, 42830, 42831, 90733 })
        foreach (var state in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active,
                     ModuleState.Overload })
        {
            var module = new FitModule(Rack.High, 0, type, state, charge);
            var input = new FitInput(16227, [module], [], [], [], SkillProfile.AllFive);
            var fit = FitCompiler.Compile(Shared.Data, input);
            if (state == ModuleState.Overload)
                Assert.Contains(fit.Issues, i => i.Code == "MODULE_STATE_UNSUPPORTED");
            else Assert.DoesNotContain(fit.Issues, i => i.Severity == IssueSeverity.Error);
            var edges = fit.Edges.Where(e => e.EffectId == 6736).ToArray();
            Assert.Equal(state == ModuleState.Active ? 1 : 0, edges.Length);
            if (state != ModuleState.Active) continue;
            var edge = Assert.Single(edges);
            Assert.Equal((new ItemAttribute(1, 5979), ModifierOperation.PostAssign, 2471),
                (edge.Target, edge.Operation, edge.Source.Attribute));
            Assert.Equal(edge.Source.Item, edge.SourceItem);
            var cold = FitCompiler.Compile(Shared.Data,
                input with { Modules = [module with { State = ModuleState.Online }] });
            foreach (var attr in new[] { 2469, 2471, 2473, 2535 })
                Assert.Equal(cold.Evaluate().Attribute("high:0", attr), fit.Evaluate().Attribute("high:0", attr));
            Assert.Equal(2, fit.Evaluate().Attribute("ship", 5979)); // native maximum, not a boolean rewrite
            var extra = module with { Index = 1 };
            Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, input with { Modules = [module, extra] }).Edges,
                e => e.EffectId == 6736);
            Assert.DoesNotContain(FitCompiler.Compile(Shared.Data,
                input with { Modules = [module with { ChargeTypeId = null }] }).Edges, e => e.EffectId == 6736);
        }
    }

    [Theory]
    [InlineData(42829, "1/5979:2471,4/54:2469,5/54:2469,9/54:2469")]
    [InlineData(42830, "1/5979:2471,4/6:2469,4/73:2469,5/6:2469,5/73:2469,9/6:2469,9/73:2469")]
    [InlineData(42831, "1/5979:2471,6/783:2469")]
    [InlineData(90733, "1/5979:2471,4/5967:2469,4/3154:2473,5/3154:2473,9/5967:2469,9/3154:2473")]
    public void CompletePackagesDeduplicateOfflineReceiversAndResolveMountedCrystals(int charge, string expected)
    {
        var items = new List<FitItem>
        {
            Item(0, ItemKind.Character, 1373), Item(1, ItemKind.Hull, 16227),
            Item(2, ItemKind.Module, 42528, 3), Item(3, ItemKind.Charge, charge, 2),
            Item(4, ItemKind.Module, 18068, 6, 3386, 16281, 25544),
            Item(5, ItemKind.Module, 25540, -1, 25544), Item(6, ItemKind.Charge, 18608, 4, 3386),
            Item(7, ItemKind.Charge, 18608, -1, 3386), Item(8, ItemKind.Drone, 1202, -1, 3386),
            Item(9, ItemKind.Module, 22229, -1, 16281), // Definition-only ice selector, not a legal burst/ice fit.
        };
        foreach (var crystal in new[] { 18608, 60281 })
        {
            items[6] = Item(6, ItemKind.Charge, crystal, 4, 3386);
            var edges = new List<Edge>();
            SpecialEffects.Handlers[6736](Shared.Data, new(edges, items, 2, 6736));
            Assert.Equal(expected, string.Join(",", edges.Select(e =>
                $"{e.Target.Item}/{e.Target.Attribute}:{e.Source.Attribute}")));
            Assert.All(edges, e => Assert.Equal((2, 6736, 2), (e.SourceItem, e.EffectId, e.Source.Item)));
            Assert.All(edges.Skip(1), e => Assert.Equal(ModifierOperation.PostPercent, e.Operation));
            foreach (var group in new[] { 1770, 1815 })
            {
                var extra = Item(10, ItemKind.Module, 42530, 3) with
                    { GroupId = group, State = ModuleState.Active };
                edges.Clear();
                SpecialEffects.Handlers[6736](Shared.Data, new(edges, [.. items, extra], 2, 6736));
                Assert.Empty(edges);
            }
        }
    }

    [Theory]
    [InlineData(42829, "high:1", 54, 2469)]
    [InlineData(42830, "high:1", 73, 2469)]
    [InlineData(42831, "high:1/charge", 783, 2469)]
    [InlineData(90733, "high:1", 3154, 2473)]
    [InlineData(90733, "ship", 5979, 2471)]
    public void FinalOperandsExplainAndSettleThroughExistingGuards(int charge, string path, int attr, int operand)
    {
        var input = new FitInput(16227,
            [new(Rack.High, 0, 43551, ModuleState.Active, charge),
             new(Rack.High, 1, 18068, ModuleState.Online, 60281)], [], [], [], SkillProfile.AllFive);
        var fit = FitCompiler.Compile(Shared.Data, input, null, runtimeStates: true);
        var source = fit.Items.Single(i => i.Path == "high:0");
        var attributes = new AttributeState(fit.Program!); fit.InitializeGuards(attributes);
        foreach (var state in new[] { ModuleState.Active, ModuleState.Online, ModuleState.Offline,
                     ModuleState.Online, ModuleState.Active })
        {
            var current = FitCompiler.Compile(Shared.Data, input with
                { Modules = [input.Modules[0] with { State = state }, input.Modules[1]] });
            attributes.SetGuard(source.Index * 3, state >= ModuleState.Online);
            attributes.SetGuard(source.Index * 3 + 1, state >= ModuleState.Active); attributes.Settle();
            var target = fit.Items.Single(i => i.Path == path);
            var expected = current.Evaluate().Items[path].TryGetValue(attr, out var value)
                ? value : Shared.Data.Attribute(attr).DefaultValue; // Inactive hull5979 is not an output root.
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected),
                BitConverter.DoubleToInt64Bits(attributes.Get(fit.Slots[new(target.Index, attr)])));
        }
        var active = FitCompiler.Compile(Shared.Data, input); var result = active.Evaluate();
        using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        ExplainTrace.Write(active, result, $"{path}:{attr}", writer);
        Assert.Contains("effect=6736 (", writer.ToString());
        Assert.Contains($"read=high:0:{operand}", writer.ToString());
        Assert.Contains("matches final bits=True", writer.ToString());
        Assert.Equal(2, result.Attribute("ship", 5979));
        Assert.True(result.Attribute("high:0", 2471) > 2); // Assignment operand is not pre-clamped or boolean.
    }

    [Fact]
    public void WeightedResidualAndSiblingGenericCoverageRemainExplicit()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6736);
        Assert.Equal((EffectCoverageCategory.Handler, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 42528, 43551, 92456 }, entry.TypeIds);
        Assert.Contains("all three weighted S2 references remain unimplemented", entry.Reason);
        foreach (var id in new[] { 6737, 6780, 3744 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    private static FitItem Item(int index, ItemKind kind, int type, int other = -1, params int[] skills)
        => new(index, kind, type, Shared.Data.Type(type).CategoryId, Shared.Data.Type(type).GroupId, null,
            index == 2 ? ModuleState.Active : ModuleState.Offline, other, 0, new HashSet<int>(skills));
}
