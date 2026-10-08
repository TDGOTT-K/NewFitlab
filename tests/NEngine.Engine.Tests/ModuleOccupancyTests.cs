using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ModuleOccupancyTests
{
    [Theory]
    [InlineData("200mm AutoCannon II,EMP S", "200mm AutoCannon II,EMP S")]
    [InlineData("200mm AutoCannon II,EMP M", "200mm AutoCannon II,EMP S")]
    [InlineData("200mm AutoCannon II,EMP S", "Light Missile Launcher I,Inferno Light Missile")]
    [InlineData("Tracking Computer II,Tracking Speed Script", "Tracking Computer II,Optimal Range Script")]
    [InlineData("Damage Control II", "Overdrive Injector System II")]
    public void FirstAdmittedModuleAndChargeOwnPosition(string first, string later)
    {
        var fit = Parse($"[Rifter, test]\n{first}\n{later}");
        var winner = fit.Modules[0] with { State = ModuleState.Active };
        var loser = fit.Modules[1] with { Rack = winner.Rack, Index = winner.Index };
        var input = fit with { Modules = [winner, loser, loser] };
        var actual = Compile(input);
        var errors = actual.Issues.Where(i => i.Code == "MODULE_SLOT_OCCUPIED").ToArray();
        Assert.Equal(2, errors.Length);
        for (var i = 0; i < errors.Length; i++)
        {
            Assert.Equal((IssueSeverity.Error, FitInput.Path(loser)), (errors[i].Severity, errors[i].Path));
            Assert.Contains($"input {i + 1}, module {loser.TypeId}, state {loser.State}", errors[i].Message);
            Assert.Contains($"input 0, module {winner.TypeId}", errors[i].Message);
            if (loser.ChargeTypeId is { } charge) Assert.Contains($"charge {charge}", errors[i].Message);
        }
        Same(Compile(fit with { Modules = [winner] }), actual);
    }

    [Fact]
    public void DuplicatesDoNotConsumeHardpointsAndDistinctRacksAndGappedPositionsCoexist()
    {
        var fit = Parse("[Rifter, test]\n[Empty Low slot]\nDamage Control II\n[Empty Med slot]\n"
            + "Sensor Booster II\n[Empty High slot]\n200mm AutoCannon II,EMP S\n200mm AutoCannon II,EMP S");
        Assert.Equal(["low:1", "med:1", "high:1", "high:2"], fit.Modules.Select(FitInput.Path));
        var baseline = Compile(fit);
        var actual = Compile(fit with { Modules = [fit.Modules[0], fit.Modules[1], fit.Modules[2],
            fit.Modules[2], fit.Modules[2], fit.Modules[3]] });
        Assert.DoesNotContain(actual.Issues, i => i.Code == "TURRET_OVERFLOW");
        Same(baseline, actual);
    }

    [Theory]
    [InlineData("Covert Ops Cloaking Device II", "HULL_RESTRICTION")]
    [InlineData("Medium Trimark Armor Pump I", "RIG_SIZE_MISMATCH")]
    [InlineData("Light Missile Launcher I", "LAUNCHER_OVERFLOW")]
    public void RejectedInputsDoNotOccupyPosition(string rejected, string code)
    {
        var fit = Parse($"[Punisher, test]\n{rejected}\n200mm AutoCannon II,EMP S");
        var first = fit.Modules[0] with { Rack = Rack.High, Index = 2 };
        var valid = fit.Modules[1] with { Index = 2 };
        var actual = Compile(fit with { Modules = [first, valid] });
        Assert.Equal(code, Assert.Single(actual.Issues, i => i.Severity == IssueSeverity.Error).Code);
        Same(Compile(fit with { Modules = [valid] }), actual);
    }

    [Theory]
    [InlineData(0, "Tengu", "MODULE_SLOT_OCCUPIED")]
    [InlineData(5, "Tengu", "SLOT_OVERFLOW")]
    [InlineData(0, "Loki", "HULL_RESTRICTION")]
    public void OnlyAdmittedSubsystemSuppliesSlotsHardpointsAndModifiers(int index, string hull, string code)
    {
        var fit = Parse("[Tengu, test]\nLight Missile Launcher I,Inferno Light Missile\n"
            + "Tengu Offensive - Accelerated Ejection Bay/offline");
        var valid = fit.Modules[1];
        var loser = valid with { Index = index };
        if (hull == "Loki") loser = Parse("[Loki, test]\nLoki Offensive - Launcher Efficiency Configuration")
            .Modules[0];
        var weapons = Enumerable.Range(0, 8).Select(i => fit.Modules[0] with { Index = i }).ToArray();
        var actual = Compile(fit with { Modules = [.. weapons, valid, loser] });
        Assert.Contains(actual.Issues, i => i.Code == code && i.Path == FitInput.Path(loser));
        Assert.Contains(actual.Issues, i => i.Code == "SLOT_OVERFLOW" && i.Path == "high:7");
        Assert.Contains(actual.Issues, i => i.Code == "LAUNCHER_OVERFLOW" && i.Path == "high:6");
        Same(Compile(fit with { Modules = [.. weapons, valid] }), actual);
        if (code != "MODULE_SLOT_OCCUPIED")
            Same(Compile(fit with { Modules = [.. weapons, valid] }),
                Compile(fit with { Modules = [loser, .. weapons, valid] }));
    }

    private static FitInput Parse(string eft)
    {
        var parsed = Eft.Parse(Shared.Data, eft, SkillProfile.AllFive);
        Assert.Empty(parsed.Errors);
        return parsed.Fit!;
    }
    private static CompiledFit Compile(FitInput fit) => FitCompiler.Compile(Shared.Data, fit);
    private static void Same(CompiledFit expected, CompiledFit actual)
    {
        Assert.Equal(expected.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)),
            actual.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)));
        Assert.Equal(expected.Slots, actual.Slots);
        Assert.Equal(expected.Edges.Select(e => e with { Formula = null }),
            actual.Edges.Select(e => e with { Formula = null }));
        Assert.Equal(expected.Edges.SelectMany(e => e.Formula ?? []), actual.Edges.SelectMany(e => e.Formula ?? []));
        var baseline = expected.Evaluate();
        var result = actual.Evaluate();
        foreach (var (path, attributes) in baseline.Items) Assert.Equal(attributes, result.Items[path]);
        Assert.Equal(baseline.Stats, result.Stats);
    }
}
