using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class NpcWeaponDisruptorCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsEveryDefaultAndSecondaryDroneBearer()
    {
        var effect = Shared.Data.Effect(6694);
        Assert.Equal((EffectCategory.Target, true, 6, 73, 54, -1, 2113),
            (effect.Category, effect.IsOffensive, effect.DischargeAttributeId, effect.DurationAttributeId,
                effect.RangeAttributeId, effect.FalloffAttributeId, effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6694);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 23510, 23725, 23727, 92467, 92468, 92469 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6694)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((18, true, type.TypeId < 92467 ? 639 : 100),
                (type.CategoryId, type.Published, type.GroupId));
            Assert.Equal(type.GroupId == 639,
                Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.EffectId == 6694).IsDefault);
            Assert.False(Shared.Data.TryGetTypeAttribute(type, 6, out _));
        }
    }
}
