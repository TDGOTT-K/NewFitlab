using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AmarrCaldariSuperweaponCoverageTests
{
    [Theory]
    [InlineData(4489, 24550)]
    [InlineData(4490, 24552)]
    public void ExactSourcePairRetainsUnresolvedNonInstallationFootprint(int id, int typeId)
    {
        var data = Shared.Data;
        var effect = data.Effect(id);
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, -1, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var bearer = Assert.Single(data.Types.ToArray(), t => data.TypeEffects(t).ToArray().Any(e => e.EffectId == id));
        Assert.Equal((typeId, 7, 588, true), (bearer.TypeId, bearer.CategoryId, bearer.GroupId, bearer.Published));
        Assert.Equal(new[] { 12, 16, id }, data.TypeEffects(bearer).ToArray().Select(e => e.EffectId));
        Assert.Equal(id, Assert.Single(data.TypeEffects(bearer).ToArray(), e => e.IsDefault).EffectId);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { typeId }, entry.TypeIds);
        foreach (var text in new[] { $"bearer{typeId}", "installation attributes only", "dependencies unresolved",
                     "online inactive", "not a whole-effect no-static verdict", "668#issuecomment-6221006523" })
            Assert.Contains(text, entry.Reason);
        foreach (var independent in new[] { 152, 163, 2402, 6642, 6647, 6648 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(data, data.Effect(independent), out _));
    }
}
