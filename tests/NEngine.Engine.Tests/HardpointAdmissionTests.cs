using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class HardpointAdmissionTests
{
    [Theory]
    [InlineData("Arbitrator", "200mm AutoCannon II,EMP S", 2, 4, "TURRET_OVERFLOW")]
    [InlineData("Rifter", "Light Missile Launcher I,Inferno Light Missile", 2, 3, "LAUNCHER_OVERFLOW")]
    [InlineData("Punisher", "Light Missile Launcher I,Inferno Light Missile", 0, 4, "LAUNCHER_OVERFLOW")]
    [InlineData("Arbitrator", "Miner II", 2, 4, "TURRET_OVERFLOW")]
    public void CountsOfflineAndExcludesEveryOverflowWithItsCharge(string hull, string weapon,
        int capacity, int count, string code)
    {
        var parsed = Eft.Parse(Shared.Data, $"[{hull}, test]\n{weapon}", SkillProfile.AllFive).Fit!;
        var modules = Enumerable.Range(0, count).Select(i => parsed.Modules[0] with
            { Index = i, State = i == 0 ? ModuleState.Offline : ModuleState.Active }).ToArray();
        var baseline = FitCompiler.Compile(Shared.Data, parsed with { Modules = modules.Take(capacity).ToArray() });
        Assert.DoesNotContain(baseline.Issues, i => i.Severity == IssueSeverity.Error);
        var compiled = FitCompiler.Compile(Shared.Data, parsed with { Modules = modules });
        Assert.Equal(modules.Skip(capacity).Select(FitInput.Path),
            compiled.Issues.Where(i => i.Code == code).Select(i => i.Path));
        Assert.All(compiled.Issues.Where(i => i.Code == code), i => Assert.Equal(IssueSeverity.Error, i.Severity));
        Assert.Equal(compiled.Issues, FitCompiler.Compile(Shared.Data, parsed with { Modules = modules }).Issues);
        SameProgramAndValues(baseline, compiled);
    }

    [Fact]
    public void LimitsAreIndependentAndFollowInputOrderWithOriginalPaths()
    {
        var fit = Eft.Parse(Shared.Data, "[Arbitrator, test]\n200mm AutoCannon II,EMP S\n"
            + "Light Missile Launcher I,Inferno Light Missile\nMiner II\n200mm AutoCannon II,EMP S",
            SkillProfile.AllFive).Fit!;
        fit = fit with { Modules = [fit.Modules[3], fit.Modules[1], fit.Modules[2], fit.Modules[0]] };
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        Assert.Equal("high:0", Assert.Single(compiled.Issues, i => i.Code == "TURRET_OVERFLOW").Path);
        SameProgramAndValues(FitCompiler.Compile(Shared.Data, fit with { Modules = fit.Modules.Take(3).ToArray() }),
            compiled);
    }

    [Theory]
    [InlineData("Loki", "Loki Offensive - Projectile Scoping Array", "200mm AutoCannon II,EMP S", 5, 102)]
    [InlineData("Tengu", "Tengu Offensive - Accelerated Ejection Bay", "Light Missile Launcher I", 6, 101)]
    public void OnlyAcceptedSubsystemsSupplyCapacityEvenOfflineAndAfterWeapons(string hull, string subsystem,
        string weapon, int capacity, int attribute)
    {
        var fit = Eft.Parse(Shared.Data, $"[{hull}, test]\n{weapon}\n{subsystem}/offline",
            SkillProfile.AllFive).Fit!;
        var weapons = Enumerable.Range(0, capacity + 1).Select(i => fit.Modules[0] with { Index = i }).ToArray();
        var baseline = FitCompiler.Compile(Shared.Data, fit with
            { Modules = [.. weapons.Take(capacity), fit.Modules[1]] });
        Assert.Equal(capacity, baseline.Evaluate().Attribute("ship", attribute));
        Assert.DoesNotContain(baseline.Issues, i => i.Severity == IssueSeverity.Error);
        var compiled = FitCompiler.Compile(Shared.Data, fit with
            { Modules = [.. weapons, fit.Modules[1], fit.Modules[1] with { Index = 5 }] });
        Assert.Equal(new[] { "sub:5", $"high:{capacity}" },
            compiled.Issues.Where(i => i.Severity == IssueSeverity.Error).Select(i => i.Path));
        SameProgramAndValues(baseline, compiled);
    }

    private static void SameProgramAndValues(CompiledFit baseline, CompiledFit actual)
    {
        Assert.Equal(Enumerable.Range(0, actual.Items.Count), actual.Items.Select(i => i.Index));
        Assert.Equal(baseline.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)),
            actual.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)));
        Assert.Equal(baseline.Slots, actual.Slots);
        Assert.Equal(baseline.Edges, actual.Edges);
        var expected = baseline.Evaluate();
        var result = actual.Evaluate();
        Assert.Equal(expected.Items.Keys, result.Items.Keys);
        foreach (var (path, attributes) in expected.Items)
            Assert.Equal(attributes, result.Items[path]);
        Assert.Equal(expected.Stats, result.Stats);
    }
}
