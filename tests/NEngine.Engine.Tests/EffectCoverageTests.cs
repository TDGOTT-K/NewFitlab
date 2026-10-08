using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class EffectCoverageTests
{
    [Fact]
    public void InventoryContainsEveryUsedEffectOnceWithExactlyItsPublishedFittingTypes()
    {
        int[] categories = [6, 7, 8, 18, 20, 23, 32, 65, 66];
        var expected = new SortedDictionary<int, SortedSet<int>>();
        foreach (var type in Shared.Data.Types)
        {
            if (!type.Published || !categories.Contains(type.CategoryId)) continue;
            foreach (var effect in Shared.Data.TypeEffects(type))
            {
                if (!expected.TryGetValue(effect.EffectId, out var types)) expected.Add(effect.EffectId, types = []);
                types.Add(type.TypeId);
            }
        }
        var entries = EffectCoverage.Generate(Shared.Data);
        Assert.Equal(2226, entries.Count); // Approved S1 scope, including Starbase and structure modules.
        Assert.Equal(expected.Keys, entries.Select(e => e.EffectId));
        foreach (var entry in entries)
        {
            Assert.Equal(expected[entry.EffectId], entry.TypeIds);
            Assert.Equal(Shared.Data.Name(Shared.Data.Effect(entry.EffectId)), entry.Name);
            Assert.False(string.IsNullOrWhiteSpace(entry.Reason));
        }
    }

    [Theory]
    [InlineData(21, EffectCoverageCategory.Generic)] // shieldCapacityBonusOnline
    [InlineData(16, EffectCoverageCategory.Handler)] // online is active, but already has a handler
    [InlineData(1730, EffectCoverageCategory.Handler)] // droneDmgBonus
    [InlineData(6731, EffectCoverageCategory.Handler)] // Afterburner
    [InlineData(6484, EffectCoverageCategory.Handler)] // emergencyHullEnergizer
    [InlineData(12916, EffectCoverageCategory.Handler)] // active breacher pod damage-received multiplier
    [InlineData(11, EffectCoverageCategory.Marker)] // low slot
    [InlineData(132, EffectCoverageCategory.Marker)] // skill profile replaces operation 9
    [InlineData(4, EffectCoverageCategory.Runtime)] // shield repair cycles
    [InlineData(6201, EffectCoverageCategory.Runtime)] // Reaper firing and timed self restrictions unimplemented
    [InlineData(6848, EffectCoverageCategory.Runtime)] // target modifiers and EffectStopper
    [InlineData(4928, EffectCoverageCategory.Handler)] // initial static armor only; no runtime adaptation
    [InlineData(6719, EffectCoverageCategory.Runtime)] // PANIC source/recipient gameplay unimplemented
    [InlineData(6732, EffectCoverageCategory.Runtime)] // recipient application unimplemented; source values generic
    [InlineData(6733, EffectCoverageCategory.Runtime)] // shield receivers; source modifiers are generic
    [InlineData(6734, EffectCoverageCategory.Runtime)] // skirmish receivers; source modifiers are generic
    [InlineData(6735, EffectCoverageCategory.Runtime)] // information receivers; source modifiers are generic
    [InlineData(6736, EffectCoverageCategory.Runtime)] // mining receivers; source modifiers are generic
    [InlineData(6753, EffectCoverageCategory.Runtime)] // phenomena receivers; duration is generic 6765
    public void RepresentativeEffectsExposeRealSupport(int id, EffectCoverageCategory expected)
    {
        Assert.Equal(expected, EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void UnsupportedModifiersAndUnknownEffectsAreNeverGenericOrMarkers()
    {
        var modifier = Shared.Data.Modifiers(Shared.Data.Effect(21))[0];
        Assert.Equal(EffectCoverageCategory.Gap,
            ModifierSupport.Classify(modifier with { Func = (ModifierFunc)255 }, out _));
        Assert.Equal(EffectCoverageCategory.Gap,
            ModifierSupport.Classify(modifier with { Operation = 9 }, out _));
        Assert.Equal(EffectCoverageCategory.Gap,
            ModifierSupport.Classify(modifier with { Domain = (ModifierDomain)255 }, out _));
        var unknown = Shared.Data.Effect(11) with { EffectId = -1 };
        Assert.Equal(EffectCoverageCategory.Gap, EffectCoverage.Classify(Shared.Data, unknown, out _));
        var unhandled = Shared.Data.Effect(132) with { EffectId = -1 };
        Assert.Equal(EffectCoverageCategory.Gap, EffectCoverage.Classify(Shared.Data, unhandled, out var reason));
        Assert.Contains("operation 9", reason);
    }

    [Fact]
    public void JsonExportIsByteReproducibleAndIdentifiesTheSource()
    {
        using var first = new MemoryStream();
        using var second = new MemoryStream();
        var entries = EffectCoverage.Generate(Shared.Data);
        var types = StaticEffectCoverage.Types(Shared.Data);
        EffectCoverageJson.Write(first, Shared.Data, entries, types, StaticEffectCoverage.Scope);
        EffectCoverageJson.Write(second, Shared.Data, entries.Reverse().ToArray(), types.Reverse().ToArray(),
            StaticEffectCoverage.Scope.Reverse().ToArray());
        Assert.Equal(first.ToArray(), second.ToArray());
        var text = System.Text.Encoding.UTF8.GetString(first.ToArray());
        Assert.DoesNotContain("\r", text); // Git LF checkout and Windows/Linux generation must agree.
        Assert.Contains(Shared.Data.SourceSha256, text);
        Assert.Contains("\"build\": 3503375", text);
    }
}
