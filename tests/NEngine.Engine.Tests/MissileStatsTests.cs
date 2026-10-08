using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MissileStatsTests
{
    [Theory]
    [InlineData(0, 33)]
    [InlineData(5, 45.375)]
    public void RocketOutputUsesTheSuppliedSkillProfile(int level, double volley)
    {
        var fit = Eft.Parse(Shared.Data, "[Rifter, rocket]\nRocket Launcher I,Scourge Rocket",
            new SkillProfile(new Dictionary<int, int>(), level)).Fit!;
        fit = fit with { Modules = [fit.Modules[0] with { State = ModuleState.Active }] };
        var result = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        Assert.Equal(volley, result.Stats["volley.missile"], 9);
        Assert.True(result.Stats["dps.missile"] > 0);
        Assert.Equal(0, result.Stats["dps.turret"]);
    }
}
