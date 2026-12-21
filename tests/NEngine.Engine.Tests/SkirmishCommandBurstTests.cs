using NEngine.Data.Export;
using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class SkirmishCommandBurstTests
{
    [Theory]
    [InlineData(42530)]
    [InlineData(43556)]
    [InlineData(92458)]
    public void AllSourcePackagesUseGenericStateAndFinalOperands(int type)
    {
        foreach (int? charge in new int?[] { null, 42838, 42839, 42840 })
        foreach (var state in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active })
        {
            var input = Input(type, charge, state);
            var fit = FitCompiler.Compile(Shared.Data, input);
            Assert.DoesNotContain(fit.Issues, i => i.Severity == IssueSeverity.Error);
            var edges = fit.Edges.Where(e => e.EffectId == 6734).ToArray();
            (string, int, int)[] expected = state != ModuleState.Active ? [] : charge switch
            {
                42838 => [("ship", 552, 2469), ("ship", 70, 2471)],
                42839 => [("med:0", 54, 2469)],
                42840 => [("med:1", 20, 2469), ("med:2", 20, 2469)],
                _ => [],
            };
            Assert.Equal(expected, edges.Select(e => (fit.Items[e.Target.Item].Path!,
                e.Target.Attribute, e.Source.Attribute)));
            Assert.All(edges, e =>
            {
                Assert.Equal((2, 2, ModifierOperation.PostPercent, true, false),
                    (e.SourceItem, e.Source.Item, e.Operation,
                        StackingRules.Penalized(fit.Items[e.SourceItem], e.Operation),
                        Shared.Data.Attribute(e.Target.Attribute).Stackable));
            });
            if (state != ModuleState.Active) continue;
            var online = FitCompiler.Compile(Shared.Data, Input(type, charge, ModuleState.Online));
            Assert.Equal(online.Evaluate().Items["high:0"], fit.Evaluate().Items["high:0"]);
        }
    }

    [Fact]
    public void SelectorUnionIsUniqueAndAdditionalSourcesStayOutsideTheSubset()
    {
        var items = FitCompiler.Compile(Shared.Data, Input(42530, 42840, ModuleState.Active)).Items.ToArray();
        var receiver = Array.FindIndex(items, i => i.Path == "med:1");
        items[receiver] = items[receiver] with { Skills = new HashSet<int> { 3450, 3454 } };
        var edges = new List<Edge>();
        SpecialEffects.Handlers[6734](Shared.Data, new(edges, items, 2, 6734));
        Assert.Single(edges, e => e.Target.Item == receiver);
        foreach (var group in new[] { 1770, 1815 })
        {
            items[receiver] = items[receiver] with { GroupId = group, Other = 3, State = ModuleState.Active };
            edges.Clear();
            SpecialEffects.Handlers[6734](Shared.Data, new(edges, items, 2, 6734));
            Assert.Empty(edges);
        }
    }

    [Fact]
    public void AllThreeWeightedReferencesRemainResidualAndSourceEffectsStayGeneric()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6734);
        Assert.Equal((EffectCoverageCategory.Handler, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 42530, 43556, 92458 }, entry.TypeIds);
        Assert.Contains("all three weighted references", entry.Reason);
        foreach (var effect in new[] { 6737, 6779, 5574 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(effect), out _));
    }

    [Theory]
    [InlineData(42530), InlineData(43556), InlineData(92458)]
    public void UndeclaredOverloadIsRejectedByExistingGenericAdmission(int type)
    {
        var fit = FitCompiler.Compile(Shared.Data, Input(type, 42838, ModuleState.Overload));
        Assert.Contains(fit.Issues, i => i.Code == "MODULE_STATE_UNSUPPORTED" && i.Path == "high:0");
        Assert.DoesNotContain(fit.Items, i => i.Path is "high:0" or "high:0/charge");
        Assert.DoesNotContain(fit.Edges, e => e.EffectId == 6734);
    }

    [Theory]
    [InlineData(42838, "ship", 552, 2469)]
    [InlineData(42838, "ship", 70, 2471)]
    [InlineData(42839, "med:0", 54, 2469)]
    [InlineData(42840, "med:1", 20, 2469)]
    public void ExplanationsRetainSourceEffectAndFinalIndependentOperands(
        int charge, string path, int attribute, int operand)
    {
        var fit = FitCompiler.Compile(Shared.Data, Input(43556, charge, ModuleState.Active));
        var result = fit.Evaluate();
        var target = fit.Items.Single(i => i.Path == path);
        var edge = Assert.Single(fit.Edges, e => e.EffectId == 6734
            && e.Target == new ItemAttribute(target.Index, attribute));
        Assert.Equal(("high:0", operand), (fit.Items[edge.Source.Item].Path, edge.Source.Attribute));
        using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        ExplainTrace.Write(fit, result, $"{path}:{attribute}", writer);
        var text = writer.ToString();
        Assert.Contains("effect=6734 (", text);
        Assert.Contains($"read=high:0:{operand}", text);
        Assert.Contains("operation=PostPercent", text);
        Assert.Contains("matches final bits=True", text);
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(fit.Program!);
        var slot = fit.Slots[edge.Source];
        Assert.Equal(BitConverter.DoubleToInt64Bits(result.Attribute("high:0", operand)),
            BitConverter.DoubleToInt64Bits(replay.Slots[slot].Value!.Value));
    }

    private static FitInput Input(int type, int? charge, ModuleState state) => new(22468,
        [new(Rack.High, 0, type, state, charge), new(Rack.Med, 0, 527, ModuleState.Offline),
         new(Rack.Med, 1, 438, ModuleState.Offline), new(Rack.Med, 2, 440, ModuleState.Offline)],
        [], [], [], SkillProfile.AllFive);
}
