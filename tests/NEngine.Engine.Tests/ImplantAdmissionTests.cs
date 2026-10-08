using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ImplantAdmissionTests
{
    [Theory]
    [InlineData(13237, 16003)] // NN-603 then NN-605: same slot, different numerical bonuses.
    [InlineData(16003, 13237)] // Reverse order must retain the first, not the strongest or lowest ID.
    [InlineData(13237, 13237)] // Identical duplicates still occupy a slot.
    [InlineData(13237, 27114)] // NN-603 and WS-615: different effects, same declared slot 6.
    public void ConflictsHaveNoInstancesEdgesOrNumericalContribution(int first, int rejected)
    {
        var fit = Eft.Parse(Shared.Data, "[Rifter, implants]\n200mm AutoCannon II,EMP S",
            SkillProfile.AllFive).Fit! with { Implants = [first, rejected, 13244] }; // SS-903: slot 9.
        var actual = FitCompiler.Compile(Shared.Data, fit);
        var expected = FitCompiler.Compile(Shared.Data, fit with { Implants = [first, 13244] });
        var issue = Assert.Single(actual.Issues, i => i.Code == "IMPLANT_SLOT_OCCUPIED");
        Assert.Equal((IssueSeverity.Error, "implant:1"), (issue.Severity, issue.Path));
        Assert.Equal($"implant {rejected}: slot 6 already occupied by implant:0", issue.Message);
        Assert.Equal(actual.Issues, FitCompiler.Compile(Shared.Data, fit).Issues);
        Assert.Equal(Enumerable.Range(0, actual.Items.Count), actual.Items.Select(i => i.Index));
        Assert.Equal(["implant:0", "implant:2"], actual.Items.Where(i => i.Kind == ItemKind.Implant)
            .Select(i => i.Path));
        Assert.Equal(expected.Items.Select(i => (i.Index, i.TypeId, i.Other)),
            actual.Items.Select(i => (i.Index, i.TypeId, i.Other)));
        Assert.Equal(expected.Slots, actual.Slots);
        Assert.Equal(expected.Edges, actual.Edges); // Same dense sources feed the explanation pipeline.
        Assert.Contains(actual.Edges, e => actual.Items[e.SourceItem].Path == "implant:0");
        Assert.Contains(actual.Edges, e => actual.Items[e.SourceItem].Path == "implant:2");
        Assert.DoesNotContain(actual.Edges, e => actual.Items[e.SourceItem].Path == "implant:1");
        var result = actual.Evaluate();
        var baseline = expected.Evaluate();
        Assert.DoesNotContain("implant:1", result.Items.Keys);
        Assert.Equal(baseline.Items.Count, result.Items.Count);
        foreach (var (path, attributes) in baseline.Items)
            Assert.Equal(attributes.Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))),
                result.Items[path == "implant:1" ? "implant:2" : path]
                    .Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))));
        Assert.Equal(baseline.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))),
            result.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))));
    }

    [Theory]
    [InlineData(33329)] // AU-79 explicitly declares special slot 79.
    [InlineData(587)] // No implantness declaration; do not infer a default slot.
    [InlineData(9947)] // Category 20 with boosterness, no explicit implant slot.
    public void OutsideConventionalExplicitSlotsRetainsExistingBehavior(int type)
    {
        var fit = new FitInput(587, [], [], [type, type], [9947, 9947], SkillProfile.AllFive);
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        Assert.DoesNotContain(compiled.Issues, i => i.Code == "IMPLANT_SLOT_OCCUPIED");
        Assert.Equal(2, compiled.Items.Count(i => i.Kind == ItemKind.Implant));
        Assert.Equal(2, compiled.Items.Count(i => i.Kind == ItemKind.Booster));
    }
}
