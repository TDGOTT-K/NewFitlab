using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AncillaryRemoteShieldCoverageTests
{
    [Fact]
    public void SourceVerdictRetainsCompleteCensusAndSeparateChargeEffect()
    {
        var effect = Shared.Data.Effect(6652);
        Assert.Equal((EffectCategory.Target, false, true, 6, 73, 54, 2044, 2116),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entries = EffectCoverage.Generate(Shared.Data);
        var entry = Assert.Single(entries, e => e.EffectId == 6652);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 41480, 41481, 41482, 41483 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6652)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((7, 1697, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(6652, Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
        }
        Assert.Equal(EffectCoverageStatus.NoStaticAttributeEffect,
            Assert.Single(entries, e => e.EffectId == 6651).Status);
        foreach (var id in new[] { 804, 3201, 2134, 6368, 6953, 6955 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void CapturedEmptyLoadedAndOverloadedSourcesDoNotAcquire6652EdgesOrLocalRepair()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var files = Directory.GetFiles(Path.Combine(root, "cases/ref/pyfa/ancillary-remote-shield-source"), "*.json");
        Assert.Equal(17, files.Length);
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
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6652);
            Assert.Equal(fit.Modules[0].ChargeTypeId is not null, compiled.Edges.Any(e => e.EffectId == 804));
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.Equal(0, result.Stats["repair.shield_hp_s"]);
            Assert.Equal(0, result.Stats["repair.armor_hp_s"]);
            foreach (var attribute in json.RootElement.GetProperty("sourceAttributes").EnumerateObject())
                Assert.Equal(attribute.Value.GetDouble(), result.Attribute("high:0", int.Parse(attribute.Name)), 9);
        }
    }
}
