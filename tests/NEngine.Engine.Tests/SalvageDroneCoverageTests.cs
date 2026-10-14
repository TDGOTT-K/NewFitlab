using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class SalvageDroneCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsPublishedAndQaCensus()
    {
        var data = Shared.Data;
        var effect = data.Effect(5163);
        Assert.Equal((EffectCategory.Target, false, false, 6, 73, 54, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == 5163);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 32787, 55760, 55761 }, entry.TypeIds);
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 5163)).ToArray();
        Assert.Equal(new[] { 32787, 44274, 55760, 55761 }, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((18, 1159, type.TypeId != 44274), (type.CategoryId, type.GroupId, type.Published));
            var sole = Assert.Single(data.TypeEffects(type).ToArray());
            Assert.Equal((5163, true), (sole.EffectId, sole.IsDefault));
        }
    }

    [Theory]
    [InlineData(32787)]
    [InlineData(55760)]
    [InlineData(55761)]
    public void DeploymentAddsNoSourceEdgesAndKeepsIndependentSkillBonuses(int type)
    {
        var values = new List<double[]>();
        foreach (var active in new[] { 0, 1 })
        {
            var fit = new FitInput(626, [], [new(0, type, 1, active)], [], [], SkillProfile.AllFive);
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 5163);
            Assert.Contains(compiled.Edges, e => e.EffectId == 5168);
            Assert.Equal(type == 55760, compiled.Edges.Any(e => e.EffectId == 8104));
            var result = compiled.Evaluate();
            Assert.Empty(result.Issues);
            values.Add(new[] { 73, 54, 902, 37 }.Select(a => result.Attribute("drone:0", a)).ToArray());
        }
        Assert.Equal(values[0], values[1]);
    }
}
