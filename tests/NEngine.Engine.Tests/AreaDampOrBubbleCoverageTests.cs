using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AreaDampOrBubbleCoverageTests
{
    [Theory]
    [InlineData(6481, 2399, 40697, 47070)]
    [InlineData(6482, 73, 40696, 47073)]
    public void PartialSourceAttributionDoesNotCertifyStandup(int id, int duration, int ordinary, int standup)
    {
        var data = Shared.Data;
        var effect = data.Effect(id);
        Assert.Equal((EffectCategory.Active, true, false, 6, duration, -1, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == id)).ToArray();
        Assert.Equal(new[] { ordinary, standup }, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            var shipModule = type.TypeId == ordinary;
            Assert.Equal((true, shipModule ? 7 : 66, shipModule ? 842 : 1331),
                (type.Published, type.CategoryId, type.GroupId));
            Assert.Equal(new[] { shipModule ? 12 : 13, 16, id },
                data.TypeEffects(type).ToArray().Select(e => e.EffectId));
            Assert.Equal(id, Assert.Single(data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
        }
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { ordinary, standup }, entry.TypeIds);
        Assert.StartsWith("partial:", entry.Reason);
        Assert.Contains("Standup source behavior remains unestablished", entry.Reason);
        Assert.Contains("not reference capture", entry.Reason);
        foreach (var independent in new[] { 2982, 6617, 7030 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(data, data.Effect(independent), out _));
    }
}
