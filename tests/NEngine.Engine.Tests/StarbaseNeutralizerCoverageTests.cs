using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StarbaseNeutralizerCoverageTests
{
    [Fact]
    public void NoStaticVerdictPreservesCompleteBatteryCensusAndUnboundCostFalloff()
    {
        var data = Shared.Data;
        var effect = data.Effect(6696);
        Assert.Equal((EffectCategory.Target, true, false, -1, 73, 98, -1, 2045),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == 6696);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 27672, 27855, 27856, 27857, 27858 }, entry.TypeIds);
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6696)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((true, 23, 837), (type.Published, type.CategoryId, type.GroupId));
            Assert.Equal(new[] { 901, 1022, 1023, 6696 }, data.TypeEffects(type).ToArray().Select(e => e.EffectId));
            Assert.Equal(6696, Assert.Single(data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
            foreach (var id in new[] { 6, 54, 2044 }) Assert.False(data.TryGetTypeAttribute(type, id, out _));
        }
    }
}
