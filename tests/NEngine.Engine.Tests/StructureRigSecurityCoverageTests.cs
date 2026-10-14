using System.Text.Json;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StructureRigSecurityCoverageTests
{
    [Fact]
    public void SecurityCoverageIsPartialWithGenericEdgesRetained()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6672);
        Assert.Equal((EffectCoverageCategory.Generic, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(32, entry.TypeIds.Count);
        Assert.StartsWith("partial:", entry.Reason);
        Assert.Contains("FitInput has no system-security context", entry.Reason);
        Assert.Equal(11, Shared.Data.Modifiers(Shared.Data.Effect(6672)).Length);
        Assert.All(Shared.Data.Modifiers(Shared.Data.Effect(6672)).ToArray(),
            m => Assert.Equal((2358, 4), (m.ModifyingAttributeId, m.Operation)));
    }

    [Fact]
    public void TypedFitRetainsHighsecValuesAndNativeDefaultMismatch()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-rig-security/source-controls.json")));
        var controls = json.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(20, controls.Length);
        for (var i = 0; i < controls.Length; i += 2)
            Assert.Equal(controls[i].GetProperty("items").GetRawText(),
                controls[i + 1].GetProperty("items").GetRawText());
        foreach (var control in controls.Where(c => c.GetProperty("requestedSecurity").GetString() == "HISEC"))
        {
            var id = control.GetProperty("typeId").GetInt32();
            var state = control.GetProperty("state").GetString() == "active" ? ModuleState.Active : ModuleState.Online;
            var compiled = FitCompiler.Compile(Shared.Data, new FitInput(35833,
                [new(Rack.Med, 0, id, state), new(Rack.Rig, 0, 37254, ModuleState.Online)], [], [], [],
                SkillProfile.AllFive));
            Assert.Contains(compiled.Edges, e => e.EffectId == 6672);
            var fit = compiled.Evaluate();
            Assert.DoesNotContain(fit.Issues, i => i.Severity == IssueSeverity.Error);
            foreach (var (name, path) in new[] { ("source", "med:0"), ("rig", "rig:0"), ("hull", "ship") })
                foreach (var a in control.GetProperty("items").GetProperty(name).EnumerateObject())
                    Assert.Equal(a.Value.GetDouble(), fit.Attribute(path, int.Parse(a.Name)), 9);
            var native = controls.First(c => c.GetProperty("typeId").GetInt32() == id
                && c.GetProperty("requestedSecurity").ValueKind == JsonValueKind.Null);
            Assert.Equal("NULLSEC", native.GetProperty("actualSecurity").GetString());
            Assert.Equal(id == 35941 ? 250 : 300, fit.Attribute("med:0", 6));
            Assert.Equal(id == 35941 ? 220.00000000000003 : 264,
                native.GetProperty("items").GetProperty("source").GetProperty("6").GetDouble());
        }
    }
}
