using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AreaDampOrBubbleCoverageTests
{
    [Theory]
    [InlineData(6481, 2399, 40697, 47070, 300000, 90000, 13500, 60000)]
    [InlineData(6482, 73, 40696, 47073, 480000, 150000, 30000, 40000)]
    public void SourceAttributionPreservesBothFamiliesAndRawInputs(int id, int duration, int ordinary, int standup,
        double ordinaryCycle, double standupCycle, double standupCost, double ordinaryDuration)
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
            foreach (var (attribute, expected) in new[]
            {
                (6, shipModule ? 8250 : standupCost), (duration, shipModule ? ordinaryCycle : standupCycle),
                (54, shipModule ? 500000 : 300000), (2280, shipModule ? ordinaryDuration : 60000),
            })
            {
                Assert.True(data.TryGetTypeAttribute(type, attribute, out var value));
                Assert.Equal(expected, value); // Pinned declarations, not captured final fit values.
            }
            foreach (var attribute in new[] { 309, 566, 2138 })
            {
                Assert.Equal(id == 6481, data.TryGetTypeAttribute(type, attribute, out var value));
                if (id == 6481) Assert.Equal(attribute == 2138 ? 2112 : shipModule ? -18 : -36, value);
            }
        }
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { ordinary, standup }, entry.TypeIds);
        Assert.Contains("sole applicable unchanged Pyfa for Standup", entry.Reason);
        Assert.Contains("gameplay remain unimplemented", entry.Reason);
        Assert.Contains("not reference capture", entry.Reason);
        foreach (var independent in new[] { 2982, 6617, 7030 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(data, data.Effect(independent), out _));
    }
}
