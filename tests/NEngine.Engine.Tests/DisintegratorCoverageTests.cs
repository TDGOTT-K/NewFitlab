using NEngine.Check;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DisintegratorCoverageTests
{
    [Fact]
    public void CompleteBearerInventoryKeepsSourceBindingsAndUnpublishedNpcsDistinct()
    {
        var effect = Shared.Data.Effect(6995);
        Assert.Equal(("targetDisintegratorAttack", NEngine.Data.EffectCategory.Target, true, 6, 51, 54, -1, 160),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.TrackingSpeedAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6995);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        int[] published = [47272, 47273, 47274, 47912, 47913, 47914, 47915, 47916, 47917, 47918, 47919,
            47920, 47921, 47922, 47923, 52236, 52238, 52240, 52915, 92514];
        Assert.Equal(published, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6995)).ToArray();
        Assert.Equal(241, bearers.Length);
        Assert.Equal(221, bearers.Count(t => !t.Published && t.CategoryId == 11));
        Assert.All(bearers.Where(t => t.Published), t =>
        {
            Assert.Equal((7, 1986), (t.CategoryId, t.GroupId));
            Assert.True(Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == 6995).IsDefault);
            Assert.False(Shared.Data.TryGetTypeAttribute(t, 158, out _));
        });
        Assert.Contains("auto-decision #172", entry.Reason);
        Assert.Contains("no comparison policy changes", entry.Reason);
        Assert.Contains("does not establish a combat range tail", entry.Reason);
    }

    [Fact]
    public void EveryGenuineStatePairRetainsPyfaFittedFalloffWithoutLegacySyntheticZero()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6995);
        Assert.Equal(1, Shared.Data.Attribute(158).DefaultValue);
        foreach (var tid in entry.TypeIds)
        foreach (var state in new[] { "online", "active" })
        {
            var id = $"inventory-disintegrator-{tid}-{state}";
            var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
            var input = Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive);
            Assert.Empty(input.Errors);
            var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(input.Fit!, c.States, c.DroneActive));
            var result = fit.Evaluate();
            var pyfa = CaseFiles.ReadReference(root, "pyfa", id)!;
            var legacy = CaseFiles.ReadReference(root, "legacy", id)!;
            Assert.Equal(1.25, pyfa.Items["high:0"][158]);
            Assert.Equal(0, legacy.Items["high:0"][158]); // Retain raw evidence; do not rewrite either reference.
            Assert.Equal(pyfa.Items["high:0"][158], result.Items["high:0"][158]);
        }
    }
}
