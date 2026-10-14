using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StructureWebCoverageTests
{
    [Fact]
    public void SourceOnlyClassificationRetainsCompleteCensusAndMetadata()
    {
        var effect = Shared.Data.Effect(6682);
        Assert.Equal("structureModuleEffectStasisWebifier", Shared.Data.Name(effect));
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, 2044, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6682);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 35943, 47351 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6682)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId)); // No publication/category/default filter.
        foreach (var type in bearers)
        {
            Assert.Equal((66, 1441, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { (13, false), (16, false), (6682, true) },
                Shared.Data.TypeEffects(type).ToArray().Select(e => (e.EffectId, e.IsDefault)));
            Assert.True(Shared.Data.TryGetTypeAttribute(type, 2138, out var resistance));
            Assert.Equal(2115, resistance);
        }
        foreach (var id in new[] { 6400, 7004 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("no admission, public API or combat expansion", entry.Reason);
    }

    [Fact]
    public void ExistingTypedSourceFitsMatchNativeControlsAndIndependentSkillBonus()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-web/source-controls.json")));
        var controls = json.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(8, controls.Length);
        foreach (var control in controls)
        {
            var active = control.GetProperty("state").GetString() == "active";
            var all5 = control.GetProperty("skills").GetString() == "all5";
            var module = new FitModule(Rack.Med, 0, control.GetProperty("typeId").GetInt32(),
                active ? ModuleState.Active : ModuleState.Online);
            var fit = new FitInput(control.GetProperty("hullTypeId").GetInt32(), [module], [], [], [],
                all5 ? SkillProfile.AllFive : new SkillProfile(new Dictionary<int, int>(), 0));
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6682);
            Assert.Contains(compiled.Edges, e => e.EffectId == 6400);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            foreach (var attribute in control.GetProperty("sourceAttributes").EnumerateObject())
                Assert.Equal(attribute.Value.GetDouble(), result.Attribute("med:0", int.Parse(attribute.Name)), 9);
            Assert.Equal(active ? 1 : 0, control.GetProperty("handlerContexts").GetArrayLength());
        }
    }
}
