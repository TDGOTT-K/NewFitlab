using NEngine.Data;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StaticDataTests
{
    private static StaticData Data => Shared.Data;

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
