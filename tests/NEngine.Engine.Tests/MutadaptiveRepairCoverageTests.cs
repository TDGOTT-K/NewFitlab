using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MutadaptiveRepairCoverageTests
{
    [Fact]
    public void SourceVerdictRetainsEveryBearerAndUnboundFalloff()
    {
        var effect = Shared.Data.Effect(7166);
        Assert.Equal((EffectCategory.Target, false, true, 6, 73, 54, -1, 2116),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 7166);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 49770, 49771, 49772, 49773, 49774 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 7166)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((7, 2018, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(7166, Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
            Assert.True(Shared.Data.TryGetTypeAttribute(type, 2044, out var falloff));
            Assert.Equal(0, falloff);
        }
        foreach (var id in new[] { 3200, 7168, 7169, 7170, 7171, 7172, 7173 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void CapturedSourceControlsHaveNo7166EdgesOrLocalRepairOutput()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var files = Directory.GetFiles(Path.Combine(root, "cases/ref/pyfa/mutadaptive-repair-source"), "*.json");
        Assert.Equal(14, files.Length);
        foreach (var file in files)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            var input = json.RootElement.GetProperty("input");
            var state = Enum.Parse<ModuleState>(input.GetProperty("states").GetProperty("high:0").GetString()!, true);
            var parsed = Eft.Parse(Shared.Data, input.GetProperty("eft").GetString()!, SkillProfile.AllFive);
            Assert.Empty(parsed.Errors);
            var fit = parsed.Fit!;
            fit = fit with { Modules = fit.Modules.Select(m => m with { State = state }).ToArray() };
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 7166);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.Equal(0, result.Stats["repair.armor_hp_s"]);
            foreach (var attribute in json.RootElement.GetProperty("sourceAttributes").EnumerateObject())
                Assert.Equal(attribute.Value.GetDouble(), result.Attribute("high:0", int.Parse(attribute.Name)), 9);
        }
    }
}
