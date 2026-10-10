using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class HackingCoverageTests
{
    [Fact]
    public void HackingRetainsEveryAnalyzerAndIndependentSourceModifiers()
    {
        var effect = Shared.Data.Effect(1738);
        Assert.Equal(("doHacking", EffectCategory.Target, 6, 73, 54, -1, -1),
            (Shared.Data.Name(effect), effect.Category, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.TrackingSpeedAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 1738)).ToArray();
        Assert.Equal(23, bearers.Length);
        Assert.All(bearers, t => Assert.True(t.CategoryId == 7 &&
            Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == 1738).IsDefault));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 1738);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 10),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Equal(bearers.Where(t => t.Published).Select(t => t.TypeId), entry.TypeIds);
        Assert.All(bearers.Where(t => t.Published), t => Assert.Equal(538, t.GroupId));
        foreach (var id in new[] { 5433, 5437, 4802, 4803, 5460 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
        Assert.Contains("separate #180 adjudication", entry.Reason);
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("unimplemented runtime behavior", entry.Reason);
    }
}
