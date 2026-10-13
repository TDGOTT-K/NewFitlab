using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class TargetPaintEntityCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsEveryDefaultAndSecondaryPainterDrone()
    {
        var effect = Shared.Data.Effect(6692);
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6692);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 23512, 23721, 23723, 92461, 92462, 92463 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6692)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((18, true, type.TypeId < 92461 ? 639 : 100),
                (type.CategoryId, type.Published, type.GroupId));
            var effects = Shared.Data.TypeEffects(type).ToArray();
            Assert.Equal(type.GroupId == 639, Assert.Single(effects, e => e.EffectId == 6692).IsDefault);
            Assert.Equal(type.GroupId == 639 ? 6692 : 10, Assert.Single(effects, e => e.IsDefault).EffectId);
            Assert.False(Shared.Data.TryGetTypeAttribute(type, 6, out _));
        }
    }
}
