using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ShipScanCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictPreservesCompleteCensusAndBindings()
    {
        var data = Shared.Data;
        var effect = data.Effect(46);
        Assert.Equal((EffectCategory.Target, false, false, 6, 73, 125, 510, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == 46);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 443, 1855, 6527 }, entry.TypeIds);
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 46)).ToArray();
        Assert.Equal(new[] { 443, 1855, 6525, 6527, 6529, 6531, 12604 }, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((7, 48, type.TypeId is 443 or 1855 or 6527),
                (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { 13, 16, 46 }, data.TypeEffects(type).ToArray().Select(e => e.EffectId));
            Assert.Equal(46, Assert.Single(data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
        }
    }

    [Theory]
    [InlineData(443)]
    [InlineData(1855)]
    [InlineData(6527)]
    public void ActivationPreservesSourceAttributesAndIndependentSurveyEdges(int type)
    {
        var values = new List<double[]>();
        foreach (var state in new[] { ModuleState.Online, ModuleState.Active })
        {
            var fit = new FitInput(587, [new(Rack.Med, 0, type, state)], [], [], [], SkillProfile.AllFive);
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 46);
            Assert.Contains(compiled.Edges, e => e.EffectId == 744);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            values.Add(new[] { 6, 73, 125, 510 }.Select(a => result.Attribute("med:0", a)).ToArray());
        }
        Assert.Equal(values[0], values[1]);
    }
}
