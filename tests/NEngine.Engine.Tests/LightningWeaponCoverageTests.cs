using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class LightningWeaponCoverageTests
{
    [Fact]
    public void CompleteBearerAuditClassifiesOnlyLightningStaticEffectAndPreservesIndependentEffects()
    {
        var effect = Shared.Data.Effect(6447);
        Assert.Equal(("lightningWeapon", EffectCategory.Target, true, false, 6, 73, -1, -1, -1, -1),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.IsAssistance,
                effect.DischargeAttributeId, effect.DurationAttributeId, effect.RangeAttributeId,
                effect.FalloffAttributeId, effect.TrackingSpeedAttributeId, effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var bearer = Assert.Single(Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6447))); // No publication, category or default filter.
        Assert.Equal((35928, 66, 1333, true, 0),
            (bearer.TypeId, bearer.CategoryId, bearer.GroupId, bearer.Published, bearer.SkillCount));
        Assert.Equal(new[] { (12, false), (16, false), (6447, true) },
            Shared.Data.TypeEffects(bearer).ToArray().Select(e => (e.EffectId, e.IsDefault)));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6447);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 35928 }, entry.TypeIds);
        foreach (var evidence in new[] { "EVE_SHIP_CATEGORY", "EVE_MODULE_CATEGORY", "BaseEffect.handler",
                     "not a no-op measurement", "ARCHITECTURE12.1(5)", "no sibling effects" })
            Assert.Contains(evidence, entry.Reason);
        foreach (var id in new[] { 208, 6417, 6475, 6679, 6565, 6568, 7008, 7030, 7039, 7040 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
        Assert.Equal(EffectCoverageStatus.Unimplemented,
            Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6672).Status);
    }
}
