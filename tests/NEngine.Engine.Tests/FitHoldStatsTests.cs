using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FitHoldStatsTests
{
    [Theory]
    [InlineData("Rifter", "")]
    [InlineData("Astrahus", "")]
    [InlineData("Retriever", "general_mining")]
    [InlineData("Rorqual", "fleet_hangar,fuel_bay,general_mining,ship_maintenance_bay")]
    public void EmitsExactlyTheHullsPositiveShipHolds(string hull, string kinds)
    {
        var input = Eft.Parse(Shared.Data, $"[{hull}, holds]", SkillProfile.AllFive).Fit!;
        var result = FitCompiler.Compile(Shared.Data, input).Evaluate();
        var expected = kinds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(k => $"hold.{k}_m3");
        Assert.Equal(expected, result.Stats.Keys.Where(k => k.StartsWith("hold.", StringComparison.Ordinal)).Order());
    }
}
