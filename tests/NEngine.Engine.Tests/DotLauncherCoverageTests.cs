using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DotLauncherCoverageTests
{
    [Fact]
    public void ChargeActionHasNoStaticWriteButRetainsRuntimeClassification()
    {
        var data = Shared.Data;
        var effect = data.Effect(12174);
        Assert.Equal((EffectCategory.Target, true, false, -1, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == 12174);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 12174)).ToArray();
        Assert.Equal(new[] { 85088, 85089 }, bearers.Select(t => t.TypeId));
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((8, 4808, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(12174, Assert.Single(data.TypeEffects(type).ToArray()).EffectId);
        }
    }

    [Theory]
    [InlineData(85087, 85084, 85088, 0)]
    [InlineData(85087, 85084, 85088, 5)]
    [InlineData(85086, 85085, 85089, 0)]
    [InlineData(85086, 85085, 85089, 5)]
    public void SourceAndOwnHullStayUnchangedWhileIndependentSkillsRemain(int hull, int launcher, int charge, int level)
    {
        var values = new List<KeyValuePair<int, double>[]>();
        foreach (var state in new[] { ModuleState.Online, ModuleState.Active })
        {
            var input = new FitInput(hull, [new(Rack.High, 0, launcher, state, charge)], [], [], [],
                new SkillProfile(new Dictionary<int, int>(), level));
            var compiled = FitCompiler.Compile(Shared.Data, input);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 12174);
            foreach (var id in new[] { 12217, 12218, 12219, 12220, 12221 })
                Assert.Contains(compiled.Edges, e => e.EffectId == id);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            foreach (var path in new[] { "ship", "high:0", "high:0/charge" })
                values.Add(result.Items[path].OrderBy(a => a.Key).ToArray());
            Assert.Equal((launcher == 85084 ? 24000 : 20000) * (1 - level * 0.1),
                result.Attribute("high:0", 51), 8);
            Assert.Equal((charge == 85088 ? 200 : 600) * (1 + level * 0.05),
                result.Attribute("high:0/charge", 5736), 8);
            Assert.Equal(0.6 * (1 + level * 0.05), result.Attribute("high:0/charge", 5737), 8);
            Assert.Equal(40000 * (1 + level * 0.1), result.Attribute("high:0/charge", 5735), 8);
            Assert.Equal(2000 * (1 + level * 0.1), result.Attribute("high:0/charge", 37), 8);
        }
        for (var i = 0; i < 3; i++) Assert.Equal(values[i], values[i + 3]);
    }
}
