using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StaticDataTests
{
    private static StaticData Data => Shared.Data;

    [Theory]
    [InlineData(1, 75.625)]
    [InlineData(1.12, 83.69222385216307)]
    public void NativeProbeOperandsCompeteAcross12838And4162(double multiplier, double expected)
    {
        var fit = FitCompiler.Compile(Data, new(22468,
            [new(Rack.High, 0, 28758, ModuleState.Online, 30488)], [], [], [], SkillProfile.AllFive));
        var launcher = fit.Items.Single(item => item.TypeId == 28758).Index;
        var probe = fit.Items.Single(item => item.TypeId == 30488).Index;
        Assert.Equal(2, Assert.Single(fit.Edges, edge => edge.EffectId == 12838
            && edge.SourceItem == launcher && edge.Target == new ItemAttribute(probe, 1371)).PenaltyGroup);
        var state = new AttributeState(fit.Program!);
        Assert.Equal(10, state.Get(fit.Slots[new(launcher, 846)]));
        state.SetBase(fit.Slots[new(launcher, 6118)], multiplier);
        state.Settle();
        Assert.Equal(expected, state.Get(fit.Slots[new(probe, 1371)]), 12);
        Assert.Null(StackingRules.GroupOverride(ModifierOperation.PostPercent, 4162, 1371));
        Assert.Null(StackingRules.GroupOverride(ModifierOperation.PostPercent, 5399, 1371));
        Assert.Null(StackingRules.GroupOverride(ModifierOperation.PostPercent, 12839, 1372));
    }

    [Fact]
    public void LooksUpTypesByNameAndReadsTheirDogma()
    {
        Assert.True(Data.TryFindType("rifter", out var id));
        ref readonly var rifter = ref Data.Type(id);
        Assert.Equal(6, rifter.CategoryId); // Ship
        Assert.True(Data.TryGetTypeAttribute(rifter, 263, out var shield) && shield > 0); // shieldCapacity
        Assert.True(Data.TryGetTypeAttribute(rifter, 4, out var mass) && mass > 0); // mass, injected from types.jsonl
        Assert.False(Data.RequiredSkills(rifter).IsEmpty);
    }

    [Fact]
    public void ParsesModifierInfoIntoTypedModifiers()
    {
        // shieldCapacityBonusOnline: shipID ItemModifier, shieldCapacity (263) += capacityBonus (72).
        ref readonly var effect = ref Data.Effect(21);
        Assert.Equal(EffectCategory.Online, effect.Category);
        var m = Assert.Single(Data.Modifiers(effect).ToArray());
        Assert.Equal((ModifierFunc.ItemModifier, ModifierDomain.Ship, 2, 263, 72),
            (m.Func, m.Domain, m.Operation, m.ModifiedAttributeId, m.ModifyingAttributeId));
    }

    [Fact]
    public void TypeAttributeListsAreSortedForBinarySearch()
    {
        foreach (var type in Data.Types)
        {
            var list = Data.TypeAttributes(type);
            for (var i = 1; i < list.Length; i++) Assert.True(list[i - 1].AttributeId < list[i].AttributeId);
        }
    }
}

internal static class Shared
{
    private static readonly Lazy<StaticData> Lazy = new(() => StaticData.LoadDefault(Root()));
    public static StaticData Data => Lazy.Value;

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "NEngine.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
