using System.Text.Json;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StructureScrambleCoverageTests
{
    [Fact]
    public void CompleteTargetRulesAndUnfilteredBearersRetainTheirSourceOnlyBoundary()
    {
        var effect = Shared.Data.Effect(6222);
        Assert.Equal((EffectCategory.Target, true, false, 6, 73, 54, -1, -1),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        var modifiers = Shared.Data.Modifiers(effect).ToArray();
        Assert.Equal(new[] { (105, 104, 2, -1), (1350, 1349, 2, 3454), (1470, 1470, 7, -1) },
            modifiers.Select(m => (m.ModifyingAttributeId, m.ModifiedAttributeId, m.Operation, m.Filter)));
        Assert.All(modifiers, m => Assert.Equal(ModifierDomain.Target, m.Domain));
        Assert.Equal(new[] { ModifierFunc.ItemModifier, ModifierFunc.LocationRequiredSkillModifier,
            ModifierFunc.ItemModifier }, modifiers.Select(m => m.Func));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6222);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 35949, 47334 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6222)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((66, 1442, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(new[] { (13, false), (16, false), (6222, true) },
                Shared.Data.TypeEffects(type).ToArray().Select(e => (e.EffectId, e.IsDefault)));
        }
        foreach (var id in new[] { 6400, 7026 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("not step(5)", entry.Reason);
        Assert.Contains("no admission, public API or combat expansion", entry.Reason);
    }

    [Fact]
    public void NativeSourcePairsKeepIndependentSkillAndScriptWritesWithoutSourceOrHull6222Edges()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/pyfa/structure-scramble/source-controls.json")));
        var controls = json.RootElement.GetProperty("controls").EnumerateArray().ToArray();
        Assert.Equal(16, controls.Length);
        foreach (var pair in controls.Chunk(2))
        {
            Assert.Equal(pair[0].GetProperty("hullAttributes").GetRawText(),
                pair[1].GetProperty("hullAttributes").GetRawText());
            FitResult? online = null;
            foreach (var control in pair)
            {
                var active = control.GetProperty("state").GetString() == "active";
                var all5 = control.GetProperty("skills").GetString() == "all5";
                var script = control.GetProperty("scriptTypeId");
                var module = new FitModule(Rack.Med, 0, control.GetProperty("typeId").GetInt32(),
                    active ? ModuleState.Active : ModuleState.Online,
                    script.ValueKind == JsonValueKind.Null ? null : script.GetInt32());
                var fit = new FitInput(35833, [module], [], [], [],
                    all5 ? SkillProfile.AllFive : new SkillProfile(new Dictionary<int, int>(), 0));
                var compiled = FitCompiler.Compile(Shared.Data, fit);
                Assert.DoesNotContain(compiled.Edges, e => e.EffectId == 6222);
                Assert.Contains(compiled.Edges, e => e.EffectId == 6400);
                Assert.Equal(script.ValueKind != JsonValueKind.Null,
                    compiled.Edges.Any(e => e.EffectId == 7026));
                var result = compiled.Evaluate();
                Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
                foreach (var attribute in control.GetProperty("sourceAttributes").EnumerateObject())
                    Assert.Equal(attribute.Value.GetDouble(), result.Attribute("med:0", int.Parse(attribute.Name)), 9);
                if (!active) online = result;
                else Assert.Equal(online!.Items["ship"].OrderBy(a => a.Key), result.Items["ship"].OrderBy(a => a.Key));
                Assert.Equal(active ? 1 : 0, control.GetProperty("handlerContexts").GetArrayLength());
            }
        }
    }
}
