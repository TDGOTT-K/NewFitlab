using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class NpcRemoteArmorRepairCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsPublishedDronesAndUnpublishedNpcBoundary()
    {
        var effect = Shared.Data.Effect(6687);
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, -1, 2116),
            (effect.Category, effect.IsAssistance, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6687);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 23523, 23709, 23711, 28197, 28201, 28205 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6687)).ToArray();
        Assert.Equal(entry.TypeIds.Append(52488), bearers.Select(t => t.TypeId));
        Assert.All(bearers, t => Assert.Equal(t.Published,
            Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == 6687).IsDefault));
        Assert.Equal(entry.TypeIds, bearers.Where(t => t.Published && t.CategoryId == 18 && t.GroupId == 640)
            .Select(t => t.TypeId));
    }
}
