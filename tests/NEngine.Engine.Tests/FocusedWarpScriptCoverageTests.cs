using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FocusedWarpScriptCoverageTests
{
    [Theory]
    [InlineData(6848, 45010, 9)]
    [InlineData(6849, 29003, 3)]
    public void SourceClassificationRetainsRecipientRulesAndIndependentScriptModifiers(int id, int type, int count)
    {
        var effect = Shared.Data.Effect(id);
        Assert.Equal((EffectCategory.Target, 1319, 73, 103), (effect.Category,
            effect.DischargeAttributeId, effect.DurationAttributeId, effect.RangeAttributeId));
        var modifiers = Shared.Data.Modifiers(effect).ToArray();
        Assert.Equal(count, modifiers.Length);
        Assert.All(modifiers, m => Assert.Equal(ModifierDomain.Target, m.Domain));
        Assert.Equal(id == 6848 ? new[] { 6441, 6442, 4921, 6208 } : [],
            modifiers.Where(m => m.Func == ModifierFunc.EffectStopper).Select(m => m.Filter));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { type }, entry.TypeIds);
        Assert.Contains("neither implements nor certifies parent3380", entry.Reason);
        foreach (var passive in new[] { 804, 3601, 3602, 3617, 3648 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(passive), out _));
    }
}
