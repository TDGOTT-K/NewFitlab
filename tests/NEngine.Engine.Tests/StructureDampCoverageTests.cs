using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StructureDampCoverageTests
{
    [Fact]
    public void SourceClassificationRetainsUnfilteredCensusAndIndependentSiblings()
    {
        var data = Shared.Data;
        var effect = data.Effect(6684);
        Assert.Equal("structureModuleEffectRemoteSensorDampener", data.Name(effect));
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, 2044, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(data), e => e.EffectId == 6684);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 35941, 47368 }, entry.TypeIds);
        var bearers = data.Types.ToArray().Where(t => data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6684)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((66, 1719, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { (13, false), (16, false), (6684, true) },
                data.TypeEffects(type).ToArray().Select(e => (e.EffectId, e.IsDefault)));
            Assert.True(data.TryGetTypeAttribute(type, 2138, out var resistance));
            Assert.Equal(2112, resistance);
        }
        foreach (var id in new[] { 6406, 6407 })
            Assert.Equal(EffectCoverageCategory.Generic, EffectCoverage.Classify(data, data.Effect(id), out _));
        Assert.DoesNotContain(data.Modifiers(data.Effect(6400)).ToArray(), m => m.Filter == 1719);
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("no admission, public API or combat expansion", entry.Reason);
    }

    [Fact]
    public void ExistingTypedSourceFitsMatchNativeControlsIncludingIndependentRig()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-damp/source-controls.json")));
        var controls = json.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(12, controls.Length);
        for (var i = 0; i < controls.Length; i += 2)
        {
            Assert.Equal(controls[i].GetProperty("sourceAttributes").GetRawText(),
                controls[i + 1].GetProperty("sourceAttributes").GetRawText());
            Assert.Equal(controls[i].GetProperty("hullAttributes").GetRawText(),
                controls[i + 1].GetProperty("hullAttributes").GetRawText());
        }
        using var highsec = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-damp/highsec-controls.json")));
        var rigControls = highsec.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(4, rigControls.Length);
        Assert.Equal("HISEC", highsec.RootElement.GetProperty("systemSecurity").GetString());
        // #596: original default-NULLSEC rig evidence is retained above; FitInput has no security context.
        foreach (var control in controls.Where(c => c.GetProperty("rigTypeId").ValueKind == JsonValueKind.Null)
            .Concat(rigControls))
        {
            var active = control.GetProperty("state").GetString() == "active";
            var all5 = control.GetProperty("skills").GetString() == "all5";
            var modules = new List<FitModule> { new(Rack.Med, 0, control.GetProperty("typeId").GetInt32(),
                active ? ModuleState.Active : ModuleState.Online) };
            if (control.GetProperty("rigTypeId").ValueKind == JsonValueKind.Number)
                modules.Add(new(Rack.Rig, 0, control.GetProperty("rigTypeId").GetInt32(), ModuleState.Online));
            var fit = new FitInput(35833, modules.ToArray(), [], [], [],
                all5 ? SkillProfile.AllFive : new SkillProfile(new Dictionary<int, int>(), 0));
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6684);
            Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6400);
            if (modules.Count == 2)
                foreach (var id in new[] { 6406, 6407 }) Assert.Contains(compiled.Edges, e => e.EffectId == id);
            var result = compiled.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            foreach (var attribute in control.GetProperty("sourceAttributes").EnumerateObject())
                Assert.Equal(attribute.Value.GetDouble(), result.Attribute("med:0", int.Parse(attribute.Name)), 9);
            Assert.Equal(active ? 1 : 0, control.GetProperty("handlerContexts").GetArrayLength());
        }
    }
}
