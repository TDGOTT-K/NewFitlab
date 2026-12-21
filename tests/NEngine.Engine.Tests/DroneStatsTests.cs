using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DroneStatsTests
{
    [Theory]
    [InlineData("Vexor", 5, "Hobgoblin II", 6, 5, "DRONE_ACTIVE_LIMIT")]
    [InlineData("Tristan", 5, "Hammerhead II", 3, 2, "DRONE_BANDWIDTH_OVERLOAD")]
    [InlineData("Vexor", 2, "Hobgoblin II", 3, 2, "DRONE_ACTIVE_LIMIT")]
    public void ExcessRequestsReportIssuesAndOutputOnlyTheFinalLaunchCapacity(string hull, int skill,
        string drone, int requested, int admitted, string code)
    {
        var fit = Eft.Parse(Shared.Data, $"[{hull}, limits]\n{drone} x{requested}",
            new SkillProfile(new Dictionary<int, int>(), skill)).Fit!;
        fit = fit with { Drones = [fit.Drones[0] with { Active = requested }] };
        var result = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        var legal = FitCompiler.Compile(Shared.Data, fit with
            { Drones = [fit.Drones[0] with { Active = admitted }] }).Evaluate();
        Assert.Single(result.Issues, i => i.Code == code);
        Assert.DoesNotContain(legal.Issues, i => i.Code is "DRONE_ACTIVE_LIMIT" or "DRONE_BANDWIDTH_OVERLOAD");
        var cost = result.Items["drone:0"][1272];
        Assert.Equal(skill - admitted, result.Stats["drone.active_remaining"]);
        Assert.Equal(result.Stats["drone.bandwidth_total_mbit_s"] - admitted * cost,
            result.Stats["drone.bandwidth_remaining_mbit_s"]);
        var expected = legal.Stats.ToDictionary();
        expected["drone.active_requested"] = requested;
        expected["drone.bandwidth_requested_mbit_s"] = requested * cost;
        Assert.Equal(expected, result.Stats);
    }

    [Fact]
    public void UtilityDronesConsumeCapacityAndFightersNeverEnterDroneDamage()
    {
        var fit = Eft.Parse(Shared.Data, "[Tristan, groups]\nHornet EC-300 x5\nHobgoblin II x2\n"
            + "Firbolg I x1", SkillProfile.AllFive).Fit!;
        fit = fit with { Drones = fit.Drones.Select(d => d with { Active = d.Count }).ToArray() };
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        Assert.Equal(new[] { WeaponOutputKind.Drone, WeaponOutputKind.Drone, WeaponOutputKind.None },
            compiled.Items.Where(i => i.Kind == ItemKind.Drone).Select(i => i.OutputKind));
        var result = compiled.Evaluate();
        Assert.Contains(result.Issues, i => i.Code == "DRONE_ACTIVE_LIMIT");
        Assert.Equal(7, result.Stats["drone.active_requested"]);
        Assert.Equal(0, result.Stats["dps.drone"]);
        Assert.Equal(0, result.Stats["volley.total"]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void InvalidGroupCountsAreRejected(int active)
    {
        var fit = Eft.Parse(Shared.Data, "[Vexor, invalid]\nHobgoblin II x2", SkillProfile.AllFive).Fit!;
        var result = FitCompiler.Compile(Shared.Data, fit with
            { Drones = [fit.Drones[0] with { Active = active }] }).Evaluate();
        Assert.Single(result.Issues, i => i.Code == "DRONE_ACTIVE_COUNT" && i.Severity == IssueSeverity.Error);
        Assert.DoesNotContain("drone:0", result.Items.Keys);
        Assert.Equal(0, result.Stats["drone.active_requested"]);
        Assert.Equal(0, result.Stats["dps.total"]);
    }
}
