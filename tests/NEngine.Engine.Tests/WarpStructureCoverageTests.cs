using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class WarpStructureCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictPreservesTargetModifierBindingsAndAllBatteryBearers()
    {
        var effect = Shared.Data.Effect(2481);
        Assert.Equal((EffectCategory.Target, true, 6, 505, 103), (effect.Category, effect.IsOffensive,
            effect.DischargeAttributeId, effect.DurationAttributeId, effect.RangeAttributeId));
        var modifier = Assert.Single(Shared.Data.Modifiers(effect).ToArray());
        Assert.Equal((ModifierFunc.ItemModifier, ModifierDomain.Target, 105, 104, 2),
            (modifier.Func, modifier.Domain, modifier.ModifyingAttributeId, modifier.ModifiedAttributeId,
                modifier.Operation));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 2481);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 17181, 17182, 27563, 27565, 27567, 27569 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 2481)).ToArray();
        Assert.Equal(entry.TypeIds.Append(42690), bearers.Select(t => t.TypeId));
        Assert.All(bearers, t => Assert.True(
            Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == 2481).IsDefault));
        Assert.All(bearers.Where(t => t.Published), t => Assert.Equal((23, 443), (t.CategoryId, t.GroupId)));
        Assert.Equal(entry.TypeIds, bearers.Where(t => t.Published).Select(t => t.TypeId));
        Assert.Equal(319, Shared.Data.Type(42690).GroupId);
        Assert.Contains("NPC usage chance 504", entry.Reason);
        Assert.Contains("source-only no-static at medium confidence", entry.Reason);
        Assert.Contains("recipient warp-scramble application remains unsupported runtime", entry.Reason);
        Assert.Contains("no fitting admission is added", entry.Reason);
    }
}
