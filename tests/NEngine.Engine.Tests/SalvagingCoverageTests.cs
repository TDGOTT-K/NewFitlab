using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class SalvagingCoverageTests
{
    [Fact]
    public void FittedSourceVerdictKeepsCompleteDefaultBearerCensus()
    {
        var data = Shared.Data;
        var effect = data.Effect(2757);
        Assert.Equal((EffectCategory.Target, false, false, 6, 73, 54, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == 2757);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 25861, 30836 }, entry.TypeIds);
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 2757)).ToArray();
        Assert.Equal(new[] { 25861, 26983, 30836, 74448 }, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((7, 1122, type.TypeId is 25861 or 30836),
                (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { 12, 16, 2757 }, data.TypeEffects(type).ToArray().Select(e => e.EffectId));
            Assert.Equal(2757, Assert.Single(data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
        }
    }
}
