using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MissileStatsTests
{
    [Theory]
    [InlineData(0, "Rocket Launcher I,Scourge Rocket", 33)]
    [InlineData(5, "Rocket Launcher I,Scourge Rocket", 45.375)]
    [InlineData(0, "Experimental SV-2000 Rapid Light Missile Launcher,Scourge Light Missile", 83)]
    [InlineData(0, "Defender Launcher I,Defender Missile I", 0)]
    public void MissileOutputUsesTheSkillProfileAndExcludesDefenders(int level, string weapon, double volley)
    {
        var fit = Eft.Parse(Shared.Data, $"[Rifter, missile]\n{weapon}",
            new SkillProfile(new Dictionary<int, int>(), level)).Fit!;
        fit = fit with { Modules = [fit.Modules[0] with { State = ModuleState.Active }] };
        var result = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        Assert.Equal(volley, result.Stats["volley.missile"], 9);
        Assert.Equal(volley > 0, result.Stats["dps.missile"] > 0);
        Assert.Equal(0, result.Stats["dps.turret"]);
    }
}
