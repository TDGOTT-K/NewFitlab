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
        var winner = fit.Modules[0];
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
    [InlineData(0, "Tengu", "MODULE_SLOT_OCCUPIED", Rack.Sub)]
    [InlineData(5, "Tengu", "SLOT_OVERFLOW", Rack.Sub)]
    [InlineData(-1, "Tengu", "MODULE_INDEX_NEGATIVE", Rack.Sub)]
    [InlineData(int.MinValue, "Tengu", "MODULE_INDEX_NEGATIVE", Rack.Sub)]
    [InlineData(0, "Loki", "HULL_RESTRICTION", Rack.Sub)]
    [InlineData(0, "Tengu", "MODULE_RACK_MISMATCH", Rack.Low)]
    [InlineData(0, "Tengu", "MODULE_RACK_MISMATCH", Rack.Med)]
    [InlineData(0, "Tengu", "MODULE_RACK_MISMATCH", Rack.High)]
    [InlineData(0, "Tengu", "MODULE_RACK_MISMATCH", Rack.Rig)]
    [InlineData(0, "Tengu", "MODULE_STATE_INVALID", Rack.Sub, (ModuleState)4)]
    [InlineData(0, "Tengu", "MODULE_STATE_INVALID", Rack.Sub, (ModuleState)255)]
    [InlineData(0, "Tengu", "MODULE_STATE_UNSUPPORTED", Rack.Sub, ModuleState.Active)]
    [InlineData(0, "Tengu", "MODULE_STATE_UNSUPPORTED", Rack.Sub, ModuleState.Overload)]
    public void OnlyAdmittedSubsystemSuppliesSlotsHardpointsAndModifiers(int index, string hull, string code,
        Rack rack, ModuleState? state = null)
    {
        var fit = Parse("[Tengu, test]\nLight Missile Launcher I,Inferno Light Missile\n"
            + "Tengu Offensive - Accelerated Ejection Bay/offline");
        var valid = fit.Modules[1];
        var loser = valid with { Index = index, Rack = rack, State = state ?? valid.State };
        if (hull == "Loki") loser = Parse("[Loki, test]\nLoki Offensive - Launcher Efficiency Configuration")
            .Modules[0];
        var weapons = Enumerable.Range(0, 8).Select(i => fit.Modules[0] with { Index = i }).ToArray();
        var actual = Compile(fit with { Modules = [.. weapons, valid, loser] });
        Assert.Contains(actual.Issues, i => i.Code == code && i.Path == FitInput.Path(loser));
        if (state is not null) Assert.StartsWith($"input 9, module {loser.TypeId}, requested state "
            + (code == "MODULE_STATE_INVALID" ? $"{(byte)state}" : $"{state}"),
            Assert.Single(actual.Issues, i => i.Code == code).Message);
        Assert.Contains(actual.Issues, i => i.Code == "SLOT_OVERFLOW" && i.Path == "high:7");
        Assert.Contains(actual.Issues, i => i.Code == "LAUNCHER_OVERFLOW" && i.Path == "high:6");
        Assert.Equal(7, actual.Evaluate().Stats["slots.high"]);
        Same(Compile(fit with { Modules = [.. weapons, valid] }), actual);
        if (code != "MODULE_SLOT_OCCUPIED")
            Same(Compile(fit with { Modules = [.. weapons, valid] }),
                Compile(fit with { Modules = [loser, .. weapons, valid] }));
        if (index < 0 || state is not null)
        {
            var alone = Compile(fit with { Modules = [.. weapons, loser] });
            Assert.Contains(alone.Issues, i => i.Code == "SLOT_OVERFLOW" && i.Path == "high:0");
            Same(Compile(fit with { Modules = weapons }), alone);
        }
    }

    [Theory]
    [InlineData("Damage Control II", "Tracking Computer II", Rack.Low, Rack.Med)]
    [InlineData("Tracking Computer II,Tracking Speed Script", "Damage Control II", Rack.Med, Rack.Low)]
    [InlineData("200mm AutoCannon II,EMP M", "Tracking Computer II", Rack.High, Rack.Med)]
    [InlineData("200mm AutoCannon II,EMP S", "Tracking Computer II", Rack.High, Rack.Med)]
    [InlineData("Small Trimark Armor Pump I", "Damage Control II", Rack.Rig, Rack.Low)]
    [InlineData("Medium Trimark Armor Pump I", "Small Trimark Armor Pump I", Rack.Rig, Rack.Rig)]
    [InlineData("Standup Stasis Webification Burst Projector", "Damage Control II", Rack.Med, Rack.Low, "Fortizar")]
    [InlineData("Standup Energy Neutralization Burst Projector", "Damage Control II", Rack.Med, Rack.Low, "Fortizar")]
    public void RackAdmissionExcludesSourcesAndLeavesLaterOccupant(string rejected, string later,
        Rack declared, Rack requested, string hull = "Rifter")
    {
        var fit = Parse($"[{hull}, test]\n{rejected}/offline\n{later}\n"
            + (hull == "Rifter" ? "200mm AutoCannon II,EMP S\n200mm AutoCannon II,EMP S\n"
                + "200mm AutoCannon II,EMP S" : ""));
        Assert.Equal(declared, fit.Modules[0].Rack);
        Assert.Equal(requested, fit.Modules[1].Rack);
        var loser = fit.Modules[0] with { Rack = requested, Index = fit.Modules[1].Index };
        var valid = fit.Modules.Skip(1).Select((m, i) => m.Rack == Rack.High ? m with { Index = i - 1 } : m).ToArray();
        foreach (var state in FitModuleStates.AcceptedStates(Shared.Data, Shared.Data.Type(loser.TypeId)))
        {
            var actual = Compile(fit with { Modules = [loser with { State = state }, .. valid] });
            var code = declared == requested ? "RIG_SIZE_MISMATCH" : "MODULE_RACK_MISMATCH";
            var error = Assert.Single(actual.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.Equal((code, FitInput.Path(loser)), (error.Code, error.Path));
            if (declared != requested)
                Assert.Equal($"module {loser.TypeId}: declared rack {declared}, requested rack {requested}",
                    error.Message);
            Same(Compile(fit with { Modules = valid }), actual);
        }
    }

    [Theory]
    [InlineData(Rack.Low, -1, null)]
    [InlineData(Rack.Med, -1, null)]
    [InlineData(Rack.High, int.MinValue, null)]
    [InlineData(Rack.Rig, -1, null)]
    [InlineData(Rack.Sub, -1, null)]
    [InlineData((Rack)5, 2, null)]
    [InlineData((Rack)255, 2, -1)]
    [InlineData((Rack)255, 2, 34319)]
    [InlineData((Rack)255, -1, 2048)] // passive state capability and malformed position are independent
    [InlineData((Rack)255, -1, int.MaxValue)]
    [InlineData(Rack.High, 0, null, (ModuleState)4)]
    [InlineData(Rack.High, 3, null, (ModuleState)255)]
    [InlineData(Rack.High, int.MaxValue, null, (ModuleState)4)]
    [InlineData(Rack.High, 0, int.MaxValue, (ModuleState)255)]
    [InlineData((Rack)255, -1, int.MaxValue, (ModuleState)255)]
    public void MalformedInputsAreExcludedBeforeTypeRackAndInstanceAdmission(Rack rack, int index, int? type,
        ModuleState? malformed = null)
    {
        var fit = Parse("[Rifter, test]\n200mm AutoCannon II,EMP S\n200mm AutoCannon II,EMP S\n"
            + "200mm AutoCannon II,EMP S");
        var rejected = fit.Modules[0] with { Rack = rack, Index = index, TypeId = type ?? fit.Modules[0].TypeId };
        foreach (var state in malformed is { } value ? [value] : Enum.GetValues<ModuleState>())
        {
            var actual = Compile(fit with { Modules = [rejected with { State = state }, .. fit.Modules] });
            var codes = new List<string>();
            if (!Enum.IsDefined(rack)) codes.Add("MODULE_RACK_INVALID");
            if (index < 0) codes.Add("MODULE_INDEX_NEGATIVE");
            if (!Enum.IsDefined(state)) codes.Add("MODULE_STATE_INVALID");
            if (Enum.IsDefined(state) && Shared.Data.TryGetType(rejected.TypeId, out var definition)
                && !FitModuleStates.Accepts(Shared.Data, definition, state)) codes.Add("MODULE_STATE_UNSUPPORTED");
            Assert.Equal(codes, actual.Issues.Select(i => i.Code));
            Assert.All(actual.Issues, i =>
            {
                Assert.Equal((IssueSeverity.Error, FitInput.Path(rejected)), (i.Severity, i.Path));
                if (i.Code == "MODULE_STATE_UNSUPPORTED")
                    Assert.StartsWith($"input 0, module {rejected.TypeId}, requested state {state}", i.Message);
                else if (i.Code == "MODULE_STATE_INVALID")
                    Assert.StartsWith($"input 0, module {rejected.TypeId}, requested state {(byte)state}", i.Message);
                else Assert.StartsWith(
                    $"input 0, module {rejected.TypeId}, requested rack {rack}, requested index {index}", i.Message);
            });
            Same(Compile(fit), actual);
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(34319)] // Confessor Defense Mode has no rack marker.
    public void UndeclaredAndUnresolvedTypesKeepExistingAdmission(int type)
    {
        var fit = Parse("[Rifter, test]") with { Modules = [new(Rack.Low, 0, type, ModuleState.Online)] };
        if (type >= 0) Assert.Null(FitModuleRacks.Declared(Shared.Data, Shared.Data.Type(type)));
        Assert.Contains(Compile(fit).Items, i => i.Path == "low:0" && i.TypeId == type);
    }

    [Theory]
    [InlineData("Damage Control II", ModuleState.Active)]
    [InlineData("Damage Control II", ModuleState.Overload)]
    [InlineData("Miner II", ModuleState.Overload)]
    [InlineData("Standup Stasis Webification Burst Projector", ModuleState.Overload, "Fortizar")]
    [InlineData("Standup Energy Neutralization Burst Projector", ModuleState.Overload, "Fortizar")]
    public void UnsupportedStateRejectsChargeWithoutReservingPosition(string name, ModuleState state,
        string hull = "Rifter")
    {
        var fit = Parse($"[{hull}, unsupported]\n{name}");
        var valid = fit.Modules[0];
        var rejected = valid with { State = state, ChargeTypeId = int.MaxValue };
        var actual = Compile(fit with { Modules = [rejected, valid] });
        Assert.Equal("MODULE_STATE_UNSUPPORTED", Assert.Single(actual.Issues).Code);
        Same(Compile(fit), actual);
    }

    [Theory]
    [InlineData(ModuleState.Online, 0)]
    [InlineData(ModuleState.Active, 1)]
    [InlineData(ModuleState.Overload, 2)]
    public void EftImpliedUnsupportedStatesClampWithWarnings(ModuleState implied, int warnings)
    {
        var parsed = Eft.Parse(Shared.Data, "[Rifter, import]\nDamage Control II\n"
            + "Modulated Deep Core Miner II,Veldspar Mining Crystal II\n"
            + "200mm AutoCannon II,EMP S\nOverdrive Injector System II/offline", SkillProfile.AllFive, implied);
        Assert.Empty(parsed.Errors);
        Assert.Equal(warnings, parsed.Warnings.Count);
        Assert.All(parsed.Warnings, i => Assert.Equal((IssueSeverity.Warning, "MODULE_STATE_CLAMPED"),
            (i.Severity, i.Code)));
        Assert.Equal(ModuleState.Online, parsed.Fit!.Modules[0].State);
        Assert.Equal(ModuleState.Offline, parsed.Fit.Modules[3].State);
        Assert.Contains("high:0/charge", Compile(parsed.Fit).Evaluate().Items.Keys);
        Assert.DoesNotContain(Compile(parsed.Fit).Issues, i => i.Severity == IssueSeverity.Error);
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
        Assert.Equal(Enumerable.Range(0, actual.Items.Count), actual.Items.Select(i => i.Index));
        Assert.Equal(expected.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)),
            actual.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)));
        Assert.Equal(expected.Slots, actual.Slots);
        Assert.Equal(expected.Edges.Select(e => e with { Formula = null }),
            actual.Edges.Select(e => e with { Formula = null }));
        Assert.Equal(expected.Edges.SelectMany(e => e.Formula ?? []), actual.Edges.SelectMany(e => e.Formula ?? []));
        var baseline = expected.Evaluate();
        var result = actual.Evaluate();
        Assert.Equal(baseline.Items.Keys, result.Items.Keys);
        foreach (var (path, attributes) in baseline.Items) Assert.Equal(
            attributes.Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))),
            result.Items[path].Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))));
        Assert.Equal(baseline.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))),
            result.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))));
    }
}
