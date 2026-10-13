using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class NpcRemoteShieldBoosterCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsCompleteShieldMaintenanceDroneFamily()
    {
        var effect = Shared.Data.Effect(6688);
        Assert.Equal((EffectCategory.Target, false, true, 6, 73, 54, -1, 2116),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6688);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 22765, 23717, 23719, 28199, 28203, 28207 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6688)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((18, 640, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.True(Assert.Single(Shared.Data.TypeEffects(type).ToArray()).IsDefault);
            Assert.True(Shared.Data.TryGetTypeAttribute(type, 6, out var cost) && cost == 0);
        }
    }
}
