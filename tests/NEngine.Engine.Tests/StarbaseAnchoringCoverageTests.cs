using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StarbaseAnchoringCoverageTests
{
    [Theory]
    [InlineData(1022, "anchorDropForStructures")]
    [InlineData(1023, "anchorLiftForStructures")]
    public void AnchoringRetainsEveryStarbaseBearerWithoutCertifyingUnsupportedFitValues(int id, string name)
    {
        var effect = Shared.Data.Effect(id);
        Assert.Equal((name, EffectCategory.Active), (Shared.Data.Name(effect), effect.Category));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        Assert.Equal((-1, -1, -1, -1, -1), (effect.DischargeAttributeId, effect.DurationAttributeId,
            effect.RangeAttributeId, effect.FalloffAttributeId, effect.TrackingSpeedAttributeId));
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == id)).ToArray();
        Assert.Equal(219, bearers.Length);
        Assert.All(bearers, t =>
        {
            Assert.Equal(23, t.CategoryId);
            foreach (var action in new[] { 1022, 1023 })
                Assert.False(Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == action).IsDefault);
        });
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 195),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Equal(bearers.Where(t => t.Published).Select(t => t.TypeId), entry.TypeIds);
        Assert.Contains("paired captures remain unsupported", entry.Reason);
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("unimplemented runtime structure behavior", entry.Reason);
    }
}
