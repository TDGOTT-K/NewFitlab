using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StructureWeaponDisruptionCoverageTests
{
    [Fact]
    public void SourceClassificationRetainsMetadataCensusAndIndependentEffects()
    {
        var effect = Shared.Data.Effect(6686);
        Assert.Equal("structureModuleEffectWeaponDisruption", Shared.Data.Name(effect));
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, 2044, 2113),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6686);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 35945, 47364 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6686)).ToArray(); // No publication/category/default filter.
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((66, 1719, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { (13, false), (16, false), (6686, true) },
                Shared.Data.TypeEffects(type).ToArray().Select(e => (e.EffectId, e.IsDefault)));
        }
        foreach (var id in new[] { 6406, 6407 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
        Assert.Contains("medium confidence under12.1(3)", entry.Reason);
        Assert.Contains("no admission, public API or combat expansion", entry.Reason);
    }

    [Fact]
    public void ExistingTypedSourceFitsMatchGeneratedNativeControls()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-weapon-disruption/source-controls.json")));
        var controls = json.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(8, controls.Length);
        foreach (var control in controls)
        {
            var active = control.GetProperty("state").GetString() == "active";
            var all5 = control.GetProperty("skills").GetString() == "all5";
            Assert.Equal(JsonValueKind.Null, control.GetProperty("scriptTypeId").ValueKind);
            var module = new FitModule(Rack.Med, 0, control.GetProperty("typeId").GetInt32(),
                active ? ModuleState.Active : ModuleState.Online);
            var fit = new FitInput(control.GetProperty("hullTypeId").GetInt32(), [module], [], [], [],
                all5 ? SkillProfile.AllFive : new SkillProfile(new Dictionary<int, int>(), 0));
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6686);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6400 && e.Target.Item == 2);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            foreach (var attribute in control.GetProperty("sourceAttributes").EnumerateObject())
                Assert.Equal(attribute.Value.GetDouble(), result.Attribute("med:0", int.Parse(attribute.Name)), 9);
            Assert.Equal(control.GetProperty("hullAttributes").GetProperty("552").GetDouble(),
                result.Attribute("ship", 552), 9);
            Assert.Equal(active ? 1 : 0, control.GetProperty("handlerContexts").GetArrayLength());
        }
    }
}
