using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class BoosterAdmissionTests
{
    [Theory]
    [InlineData(9950, 15463, 1)]
    [InlineData(15463, 9950, 1)] // First wins, regardless of ID or numerical bonus.
    [InlineData(9950, 9950, 1)] // Identical duplicates conflict.
    [InlineData(3898, 9950, 1)] // Event declarations use the same boundary.
    [InlineData(59189, 15466, 2)]
    [InlineData(59192, 9947, 3)]
    public void ConflictsHaveNoInstancesEdgesOrNumericalContribution(int first, int rejected, int slot)
    {
        var others = new[] { 9950, 15466, 9947 }.Where(t => Shared.Data.TryGetTypeAttribute(
            Shared.Data.Type(t), 1087, out var s) && s != slot).ToArray();
        var fit = Eft.Parse(Shared.Data, "[Rifter, boosters]\n200mm AutoCannon II,EMP S\nMiner II",
            SkillProfile.AllFive).Fit! with { Implants = [2082, 9941, 9942],
                Boosters = [others[0], first, rejected, others[1]] };
        var actual = FitCompiler.Compile(Shared.Data, fit);
        var expected = FitCompiler.Compile(Shared.Data, fit with { Boosters = [others[0], first, others[1]] });
        var issue = Assert.Single(actual.Issues, i => i.Code == "BOOSTER_SLOT_OCCUPIED");
        Assert.Equal((IssueSeverity.Error, "booster:2"), (issue.Severity, issue.Path));
        Assert.Equal($"booster {rejected}: slot {slot} already occupied by booster:1", issue.Message);
        Assert.Equal(actual.Issues, FitCompiler.Compile(Shared.Data, fit).Issues);
        Assert.DoesNotContain(actual.Issues, i => i.Code == "IMPLANT_SLOT_OCCUPIED");
        Assert.Equal(Enumerable.Range(0, actual.Items.Count), actual.Items.Select(i => i.Index));
        Assert.Equal(["booster:0", "booster:1", "booster:3"], actual.Items.Where(i => i.Kind == ItemKind.Booster)
            .Select(i => i.Path));
        Assert.Equal(expected.Items.Select(i => (i.Index, i.TypeId, i.Other)),
            actual.Items.Select(i => (i.Index, i.TypeId, i.Other)));
        Assert.Equal(expected.Slots, actual.Slots);
        Assert.Equal(expected.Edges, actual.Edges);
        Assert.Contains(actual.Edges, e => actual.Items[e.SourceItem].Path == "booster:1");
        Assert.DoesNotContain(actual.Edges, e => actual.Items[e.SourceItem].Path == "booster:2");
        var (result, baseline) = (actual.Evaluate(), expected.Evaluate());
        Assert.Equal(baseline.Items.Count, result.Items.Count);
        foreach (var item in expected.Items.Where(i => i.Path is not null))
            Assert.Equal(baseline.Items[item.Path!], result.Items[actual.Items[item.Index].Path!]);
        Assert.Equal(baseline.Stats, result.Stats);
    }
    [Theory]
    [InlineData(2838)] // Explicit slot 4.
    [InlineData(56153)] // Explicit slot 32.
    [InlineData(56154)] // Explicit slot 33.
    [InlineData(57282)] // Explicit slot 501.
    [InlineData(13237)] // Category 20, no boosterness declaration.
    [InlineData(587)] // Other category, no declaration.
    public void OutsideApprovedExplicitSlotsRetainsBothInstances(int type)
    {
        var compiled = FitCompiler.Compile(Shared.Data, new(587, [], [], [], [type, type], SkillProfile.AllFive));
        Assert.DoesNotContain(compiled.Issues, i => i.Code == "BOOSTER_SLOT_OCCUPIED");
        Assert.Equal(["booster:0", "booster:1"], compiled.Items.Where(i => i.Kind == ItemKind.Booster)
            .Select(i => i.Path));
    }
}
