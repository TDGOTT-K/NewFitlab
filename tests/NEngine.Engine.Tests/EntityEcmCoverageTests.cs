using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class EntityEcmCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsDroneFamiliesAndCompleteNpcBoundary()
    {
        var effect = Shared.Data.Effect(6695);
        Assert.Equal((EffectCategory.Target, true, false, -1, 929, 936, -1, 2253),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6695);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 23473, 23705, 23707, 92039, 92040, 92041 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6695)).ToArray();
        Assert.Equal(95, bearers.Length);
        Assert.Equal(entry.TypeIds, bearers.Where(t => t.Published).Select(t => t.TypeId));
        Assert.All(bearers.Where(t => !t.Published), t => Assert.Equal(11, t.CategoryId));
        foreach (var type in bearers)
        {
            Assert.Equal(type.TypeId is 2909 or 3526 or 50177 or 23473 or 23705 or 23707,
                Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.EffectId == 6695).IsDefault);
            if (!type.Published) continue;
            Assert.Equal((18, type.TypeId < 92039 ? 639 : 100), (type.CategoryId, type.GroupId));
            Assert.Equal(type.GroupId == 639, Shared.Data.TryGetTypeAttribute(type, 6, out var cost));
            if (type.GroupId == 639) Assert.Equal(1, cost);
        }
    }
}
