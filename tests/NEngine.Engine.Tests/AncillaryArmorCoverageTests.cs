using NEngine.Check;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AncillaryArmorCoverageTests
{
    [Fact]
    public void CensusAndSourceVerdictPreserveSiblingModifiers()
    {
        var effect = Shared.Data.Effect(6651);
        Assert.Equal((EffectCategory.Target, false, true, 6, 73, 54, 2044, 2116),
            (effect.Category, effect.IsOffensive, effect.IsAssistance, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6651);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 41476, 41477, 41478, 41479 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6651)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((7, 1698, true), (type.CategoryId, type.GroupId, type.Published));
            Assert.Equal(6651, Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.IsDefault).EffectId);
        }
        foreach (var id in new[] { 3200, 6953, 2135, 6373, 6956, 6957 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void EveryLoadedAndEmptyControlKeepsSourceAndDerivedAmountsSeparate()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var files = Directory.GetFiles(Path.Combine(root, "cases/fits"), "inventory-ancillary-armor-*.json");
        Assert.Equal(20, files.Length);
        var carriers = Shared.Data.Effects.ToArray().SelectMany(e => Shared.Data.Modifiers(e).ToArray())
            .Where(m => m.Operation == 0 && m.ModifyingAttributeId == 280
                && m.Func == ModifierFunc.ItemModifier && m.Domain == ModifierDomain.Ship)
            .Select(m => m.ModifiedAttributeId).ToHashSet();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), carriers);
        var loadedCount = 0;
        foreach (var file in files)
        {
            var input = CaseFiles.ReadCase(file);
            var parsed = Eft.Parse(Shared.Data, input.Eft, SkillProfile.AllFive);
            Assert.Empty(parsed.Errors);
            var fit = FitCompiler.Compile(Shared.Data,
                CaseFiles.WithStates(parsed.Fit!, input.States, input.DroneActive));
            Assert.DoesNotContain(fit.Edges, e => e.EffectId == 6651);
            var result = fit.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.Equal(0, result.Stats["repair.armor_hp_s"]);
            var id = Path.GetFileNameWithoutExtension(file);
            var refs = new[] { "pyfa", "legacy" }.Select(s =>
                (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
            var judged = comparer.Judge(fit, result, refs);
            Assert.Empty(judged.Mismatches);
            Assert.Empty(judged.Disputes);
            foreach (var aid in new[] { 6, 73, 84, 54, 2044, 1886, 56, 1795 })
                Assert.Equal(refs[0].Item2.Items["high:0"][aid], result.Attribute("high:0", aid), 9);
            if (!id.Contains("-loaded-", StringComparison.Ordinal))
            {
                Assert.Empty(judged.Adjudications);
                continue;
            }
            loadedCount++;
            Assert.Contains("legacy loaded-source observation incompatible",
                Assert.Single(judged.Adjudications).Detail);
            Assert.NotEqual(refs[0].Item2.Items["high:0"][84], refs[1].Item2.Items["high:0"][84]);
            result.Items["high:0"][84] = refs[1].Item2.Items["high:0"][84];
            Assert.Contains(comparer.Judge(fit, result, refs).Mismatches, f => f.Target?.Attribute == 84);
        }
        Assert.Equal(10, loadedCount);
    }
}
