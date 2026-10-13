using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StructureNeutralizerCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsTheCompleteStructureModuleCensus()
    {
        var effect = Shared.Data.Effect(6216);
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, 2044, 2045),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6216);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 35924, 35925, 46575, 47330, 47332 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6216)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((66, 1329, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(6216, Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
        }
    }

    [Fact]
    public void ExistingTypedFitsPreserveTheNativePyfaSourceControlsWithoutEffectEdges()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-neutralizer/source-controls.json")));
        var controls = json.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(10, controls.Length);
        foreach (var control in controls)
        {
            var active = control.GetProperty("state").GetString() == "active";
            var module = new FitModule(Rack.High, 0, control.GetProperty("typeId").GetInt32(),
                active ? ModuleState.Active : ModuleState.Online);
            var fit = new FitInput(control.GetProperty("hullTypeId").GetInt32(), [module], [], [], [],
                SkillProfile.AllFive);
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6216);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            foreach (var attribute in control.GetProperty("sourceAttributes").EnumerateObject())
                Assert.Equal(attribute.Value.GetDouble(), result.Attribute("high:0", int.Parse(attribute.Name)), 9);
            Assert.Equal(active ? 1 : 0, control.GetProperty("handlerContexts").GetArrayLength());
        }
    }
}
