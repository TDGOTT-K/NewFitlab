using NEngine.Dogma.Fit;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class DroneAdmissionTests
{
    [Theory]
    [InlineData("Hobgoblin II", "Hobgoblin II", 1, 1, 7, "DRONE_GROUP_INDEX_OCCUPIED")]
    [InlineData("Hobgoblin II", "Hammerhead II", 1, 1, 7, "DRONE_GROUP_INDEX_OCCUPIED")]
    [InlineData("Hammerhead II", "Hobgoblin II", 1, 1, 7, "DRONE_GROUP_INDEX_OCCUPIED")]
    [InlineData("Hornet EC-300", "Hobgoblin II", 1, 1, 7, "DRONE_GROUP_INDEX_OCCUPIED")]
    [InlineData("Firbolg I", "Hobgoblin II", 1, 1, 7, "DRONE_GROUP_INDEX_OCCUPIED")]
    [InlineData("Hobgoblin II", "Hammerhead II", 1, 0, 7, "DRONE_GROUP_INDEX_OCCUPIED")]
    [InlineData("Hobgoblin II", "Hammerhead II", 0, 0, 7, "DRONE_GROUP_INDEX_OCCUPIED")]
    [InlineData("Hobgoblin II", "Hammerhead II", -1, 0, 7, "DRONE_ACTIVE_COUNT")]
    [InlineData("Hobgoblin II", "Hammerhead II", 2, -1, 7, "DRONE_ACTIVE_COUNT")]
    [InlineData("Hobgoblin II", "Hammerhead II", 2, 3, 7, "DRONE_ACTIVE_COUNT")]
    [InlineData("Hobgoblin II", "Hobgoblin II", 1, 1, 11, null)]
    public void FirstAdmittedGroupOwnsIndexWithoutChangingOtherContributions(string first, string later,
        int count, int active, int laterIndex, string? code)
    {
        var parsed = Eft.Parse(Shared.Data, $"[Tristan, admission]\n{first} x1\n{later} x6\nHobgoblin II x2",
            SkillProfile.AllFive);
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit!;
        var winner = fit.Drones[0] with { Index = 7, Count = count, Active = active };
        var loser = fit.Drones[1] with { Index = laterIndex, Active = 5 };
        var tail = fit.Drones[2] with { Index = 19, Active = 2 };
        var actual = FitCompiler.Compile(Shared.Data, fit with { Drones = [winner, loser, tail] });
        var expected = FitCompiler.Compile(Shared.Data, fit with { Drones = code == "DRONE_ACTIVE_COUNT"
            ? [loser, tail] : code is null ? [winner, loser, tail] : [winner, tail] });
        var result = actual.Evaluate(); // Exercise duplicate-path projection as well as instance admission.
        if (code is not null)
        {
            var issue = Assert.Single(actual.Issues, i => i.Code == code);
            Assert.Equal((IssueSeverity.Error, "drone:7"), (issue.Severity, issue.Path));
            if (code == "DRONE_GROUP_INDEX_OCCUPIED") Assert.Equal(
                $"input 1, drone {loser.TypeId}: group index already occupied by input 0, drone {winner.TypeId}",
                issue.Message);
        }
        Assert.Equal(code is null ? 3 : 2, actual.Items.Count(i => i.Kind == ItemKind.Drone));
        Assert.Contains(actual.Items, i => i.Kind == ItemKind.Drone && i.Path == "drone:19");
        Assert.Equal(Enumerable.Range(0, actual.Items.Count), actual.Items.Select(i => i.Index));
        Assert.Equal(expected.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.OutputKind)),
            actual.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.OutputKind)));
        Assert.Equal(expected.Slots, actual.Slots);
        Assert.Equal(expected.Edges.Select(e => e with { Formula = null }),
            actual.Edges.Select(e => e with { Formula = null }));
        Assert.Equal(expected.Edges.SelectMany(e => e.Formula ?? []), actual.Edges.SelectMany(e => e.Formula ?? []));
        var baseline = expected.Evaluate();
        Assert.Equal(baseline.Issues, result.Issues.Where(i => i.Code != code));
        Assert.Equal(baseline.Items.Keys, result.Items.Keys);
        foreach (var (path, attributes) in baseline.Items) Assert.Equal(
            attributes.Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))),
            result.Items[path].Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))));
        Assert.Equal(baseline.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))),
            result.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))));
    }
}
