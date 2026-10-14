using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StructureEcmCoverageTests
{
    [Fact]
    public void SourceOnlyVerdictRetainsAllBearersAndIndependentEffects()
    {
        var effect = Shared.Data.Effect(6685);
        Assert.Equal("structureModuleEffectECM", Shared.Data.Name(effect));
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, 2044, 2253),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6685);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 35940, 46577, 47338 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6685)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId)); // Unfiltered census.
        foreach (var type in bearers)
        {
            Assert.Equal((66, 1332, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { (13, false), (16, false), (6685, true) },
                Shared.Data.TypeEffects(type).ToArray().Select(e => (e.EffectId, e.IsDefault)));
        }
        foreach (var id in new[] { 6400, 6406, 6407, 6322, 6323, 6324, 6325 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("no admission, public API or combat expansion", entry.Reason);
    }

    [Fact]
    public void ExistingTypedFitsMatchNativeSourceControlsIncludingEveryScript()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-ecm/source-controls.json")));
        var controls = json.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(14, controls.Length);
        foreach (var control in controls)
        {
            var active = control.GetProperty("state").GetString() == "active";
            var script = control.GetProperty("scriptTypeId");
            var module = new FitModule(Rack.Med, 0, control.GetProperty("typeId").GetInt32(),
                active ? ModuleState.Active : ModuleState.Online,
                script.ValueKind == JsonValueKind.Null ? null : script.GetInt32());
            var fit = new FitInput(control.GetProperty("hullTypeId").GetInt32(), [module], [], [], [],
                SkillProfile.AllFive);
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6685);
            if (module.ChargeTypeId.HasValue)
                foreach (var id in new[] { 6322, 6323, 6324, 6325 })
                    Assert.Contains(compiled.Edges, e => e.EffectId == id);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            foreach (var attribute in control.GetProperty("sourceAttributes").EnumerateObject())
                Assert.Equal(attribute.Value.GetDouble(), result.Attribute("med:0", int.Parse(attribute.Name)), 9);
            Assert.Equal(active ? 1 : 0, control.GetProperty("handlerContexts").GetArrayLength());
        }
    }
}
