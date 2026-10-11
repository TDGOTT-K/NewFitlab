using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ModuleLimitTests
{
    [Theory]
    [InlineData("Revelation", "Capital Emergency Hull Energizer II", "Damage Control II", 1)]
    [InlineData("Rifter", "Damage Control I", "Damage Control II", 1)]
    [InlineData("Armageddon", "Limited Hyperspatial Accelerator", "Prototype Hyperspatial Accelerator", 3)]
    [InlineData("Revelation", "Capital Ancillary Shield Booster,Navy Cap Booster 3200",
        "Medium Ancillary Shield Booster,Navy Cap Booster 50", 1)]
    [InlineData("Rifter", "Medium Ancillary Shield Booster,Navy Cap Booster 50",
        "Medium Ancillary Shield Booster,Navy Cap Booster 50", 3)]
    public void GroupLimitsCountDistinctTypesAndOfflineInInputOrder(string hull, string first, string later,
        int limit)
    {
        var fit = Parse($"[{hull}, test]\n{first}\n{later}");
        var count = Math.Min(limit + 2, hull == "Rifter" ? 3 : 5);
        var modules = Enumerable.Range(0, count).Select(i => (i == 0 ? fit.Modules[0] : fit.Modules[1]) with
            { Index = count - i - 1, State = i == 0 ? ModuleState.Offline : ModuleState.Online }).ToArray();
        var actual = Compile(fit with { Modules = modules });
        var errors = actual.Issues.Where(i => i.Code == "MODULE_GROUP_LIMIT").ToArray();
        Assert.Equal(modules.Skip(limit).Select(FitInput.Path), errors.Select(i => i.Path));
        Assert.All(errors, i => Assert.Equal(IssueSeverity.Error, i.Severity));
        Same(Compile(fit with { Modules = modules.Take(limit).ToArray() }), actual);
        Assert.Equal(actual.Issues, Compile(fit with { Modules = modules }).Issues);
    }

    [Theory]
    [InlineData(28352, 42522, Rack.High, 2048, Rack.Low, "MODULE_GROUP_LIMIT")]
    [InlineData(35833, 35944, Rack.Med, 47069, Rack.Med, "MODULE_TYPE_LIMIT")]
    public void TypeAllowancesAreIndependentFromOtherTypesAndGroups(int hull, int first, Rack firstRack,
        int other, Rack otherRack, string secondCode)
    {
        var fit = new FitInput(hull, [], [], [], [], SkillProfile.AllFive);
        var a = new FitModule(firstRack, 0, first, ModuleState.Offline);
        var b = new FitModule(otherRack, 1, other, ModuleState.Online);
        var actual = Compile(fit with { Modules = [a, a with { Index = 2 }, b, b with { Index = 3 }] });
        Assert.Equal(new[] { "MODULE_TYPE_LIMIT", secondCode }, actual.Issues
            .Where(i => i.Code is "MODULE_TYPE_LIMIT" or "MODULE_GROUP_LIMIT").Select(i => i.Code));
        Same(Compile(fit with { Modules = [a, b] }), actual);
    }

    [Theory]
    [InlineData(Rack.Low, 0)]
    [InlineData(Rack.Med, -1)]
    [InlineData(Rack.Med, 9)]
    [InlineData(Rack.Med, 1)]
    public void PhysicallyExcludedDeclarerCannotLimitUndeclaringPeers(Rack rack, int index)
    {
        var fit = Parse("[Revelation, test]\nCapital Ancillary Shield Booster\n"
            + "Medium Ancillary Shield Booster\nMedium Ancillary Shield Booster");
        var peers = fit.Modules.Skip(1).ToArray();
        var actual = Compile(fit with { Modules = [.. peers, fit.Modules[0] with { Rack = rack, Index = index }] });
        Assert.DoesNotContain(actual.Issues, i => i.Code == "MODULE_GROUP_LIMIT");
        Same(Compile(fit with { Modules = peers }), actual);
    }

    [Theory]
    [InlineData("Revelation", "Medium Ancillary Shield Booster,Navy Cap Booster 50",
        "Capital Ancillary Shield Booster,Navy Cap Booster 3200",
        "Medium Ancillary Shield Booster,Navy Cap Booster 50")]
    [InlineData("Rifter", "Damage Control II", "Damage Control II", "Overdrive Injector System II")]
    [InlineData("Revelation", "Capital Ancillary Shield Booster,Navy Cap Booster 3200",
        "Capital Ancillary Shield Booster,Navy Cap Booster 3200", "Sensor Booster II,Scan Resolution Script")]
    public void QuantityRejectionLeavesDeclarationsAndPositionFree(string hull, string first, string rejected,
        string later)
    {
        var fit = Parse($"[{hull}, test]\n{first}\n{rejected}\n{later}");
        var valid = fit.Modules[2] with { Index = fit.Modules[1].Index };
        var baseline = Compile(fit with { Modules = [fit.Modules[0], valid] });
        foreach (var state in FitModuleStates.AcceptedStates(Shared.Data, Shared.Data.Type(fit.Modules[1].TypeId)))
        {
            var declarer = fit.Modules[1] with { State = state };
            var actual = Compile(fit with { Modules = [fit.Modules[0], declarer, valid,
                declarer with { Index = 3 }] });
            Assert.Equal(new[] { FitInput.Path(declarer), FitInput.Path(declarer with { Index = 3 }) },
                actual.Issues.Where(i => i.Code == "MODULE_GROUP_LIMIT").Select(i => i.Path));
            Assert.DoesNotContain(actual.Issues, i => i.Code == "MODULE_SLOT_OCCUPIED");
            Same(baseline, actual);
        }
    }

    private static FitInput Parse(string eft) => Eft.Parse(Shared.Data, eft, SkillProfile.AllFive).Fit!;
    private static CompiledFit Compile(FitInput fit) => FitCompiler.Compile(Shared.Data, fit);
    private static void Same(CompiledFit expected, CompiledFit actual)
    {
        Assert.Equal(expected.Items.Select(i => (i.Index, i.Kind, i.TypeId, i.Path, i.State, i.Other)),
            actual.Items.Select(i => (i.Index, i.Kind, i.TypeId, i.Path, i.State, i.Other)));
        Assert.Equal(Enumerable.Range(0, actual.Items.Count), actual.Items.Select(i => i.Index));
        Assert.Equal(expected.Edges, actual.Edges);
        var result = actual.Evaluate();
        foreach (var (path, attributes) in expected.Evaluate().Items) Assert.Equal(attributes, result.Items[path]);
        Assert.Equal(expected.Evaluate().Stats, result.Stats);
    }
}
