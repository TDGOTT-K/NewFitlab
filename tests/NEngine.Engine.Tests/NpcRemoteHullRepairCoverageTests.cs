using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class NpcRemoteHullRepairCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsCompleteHullDroneInventory()
    {
        var effect = Shared.Data.Effect(6689);
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, -1, 2116),
            (effect.Category, effect.IsAssistance, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6689);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 33671, 33704, 33706, 33708, 33710, 33712 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6689)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        Assert.All(bearers, t => Assert.Equal((true, 18, 640, true),
            (t.Published, t.CategoryId, t.GroupId, Assert.Single(Shared.Data.TypeEffects(t).ToArray()).IsDefault)));
    }
}
