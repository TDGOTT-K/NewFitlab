using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(FitPerformanceCollection))]
public sealed class RepairStatsTests
{
    [Theory]
    [InlineData("Rifter", "Small Ancillary Armor Repairer,Nanite Repair Paste")]
    [InlineData("Rifter", "Small Ancillary Shield Booster,Navy Cap Booster 25")]
    [InlineData("Rifter", "Small Remote Armor Repairer II")]
    [InlineData("Rifter", "Small Remote Shield Booster II")]
    [InlineData("Rifter", "Small Hull Repairer II")]
    [InlineData("Revelation", "Capital Armor Repairer I")]
    [InlineData("Phoenix", "Capital Shield Booster I")]
    public void RepairSliceExcludesChargedRemoteHullAndCapitalFamilies(string hull, string module)
    {
        var fit = Eft.Parse(Shared.Data, $"[{hull}, repair boundary]\n{module}", SkillProfile.AllFive).Fit!;
        fit = fit with { Modules = [fit.Modules[0] with { State = ModuleState.Active }] };
        var result = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        Assert.Contains(FitInput.Path(fit.Modules[0]), result.Items.Keys);
        Assert.Equal(0, result.Stats["repair.armor_hp_s"]);
        Assert.Equal(0, result.Stats["repair.shield_hp_s"]);
    }
}
