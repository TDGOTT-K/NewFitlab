using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CargoScanCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictPreservesPublishedAndUnpublishedCensus()
    {
        var data = Shared.Data;
        var effect = data.Effect(47);
        Assert.Equal((EffectCategory.Target, false, false, 6, 73, 126, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == 47);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 442, 2038, 6131, 6135 }, entry.TypeIds);
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 47)).ToArray();
        Assert.Equal(new[] { 442, 2038, 6129, 6131, 6133, 6135 }, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((7, 47, type.TypeId is not (6129 or 6133)),
                (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { 13, 16, 47 }, data.TypeEffects(type).ToArray().Select(e => e.EffectId));
            Assert.Equal(47, Assert.Single(data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
        }
    }

    [Theory]
    [InlineData(587, 442)]
    [InlineData(587, 2038)]
    [InlineData(587, 6131)]
    [InlineData(587, 6135)]
    [InlineData(28352, 2038)]
    public void ActivationAddsNoAttributeEdgesAndKeepsIndependentHullRangeBonus(int hull, int type)
    {
        var values = new List<double[]>();
        foreach (var state in new[] { ModuleState.Online, ModuleState.Active })
        {
            var fit = new FitInput(hull, [new(Rack.Med, 0, type, state)], [], [], [], SkillProfile.AllFive);
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 47);
            Assert.Equal(hull == 28352, compiled.Edges.Any(e => e.EffectId == 3493));
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            values.Add(new[] { 6, 73, 126 }.Select(a => result.Attribute("med:0", a)).ToArray());
        }
        Assert.Equal(values[0], values[1]);
    }
}
