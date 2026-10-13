using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class EntityEnergyNeutralizerCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsBothDroneFamiliesAndExcludesNpcFitting()
    {
        var effect = Shared.Data.Effect(6691);
        Assert.Equal((EffectCategory.Target, true, false, -1, 942, 98, -1, 2045),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6691);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 22572, 23659, 23702, 92036, 92037, 92038 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6691)).ToArray();
        Assert.Equal(211, bearers.Length);
        Assert.Equal(entry.TypeIds, bearers.Where(t => t.Published).Select(t => t.TypeId));
        Assert.All(bearers.Where(t => !t.Published), t => Assert.Equal(11, t.CategoryId));
        foreach (var type in bearers)
        {
            Assert.Equal(type.Published && type.GroupId == 544,
                Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.EffectId == 6691).IsDefault);
            if (!type.Published) continue;
            Assert.Equal((18, type.TypeId < 92036 ? 544 : 100), (type.CategoryId, type.GroupId));
            Assert.False(Shared.Data.TryGetTypeAttribute(type, 6, out _));
        }
    }
}
