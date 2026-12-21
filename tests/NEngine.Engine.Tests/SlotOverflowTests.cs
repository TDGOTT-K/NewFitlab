using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class SlotOverflowTests
{
    [Fact]
    public void OverflowSkipsItsChargeWhileRetainedModulesStillUseChargeAdmission()
    {
        var fit = Eft.Parse(Shared.Data, "[Rifter, test]\n200mm AutoCannon II,EMP M\n"
            + "Sensor Booster II,Tracking Speed Script", SkillProfile.AllFive).Fit!;
        fit = fit with { Modules = fit.Modules.Select(m => m.Rack == Rack.High ? m with { Index = 3 } : m).ToList() };
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        Assert.Equal(["SLOT_OVERFLOW", "CHARGE_GROUP_MISMATCH"], compiled.Issues.Select(i => i.Code));
        Assert.Equal(["high:3", "med:0/charge"], compiled.Issues.Select(i => i.Path));
        Assert.Equal(-1, Assert.Single(compiled.Items, i => i.Kind == ItemKind.Module).Other);
        Assert.DoesNotContain(compiled.Items, i => i.Kind == ItemKind.Charge);
    }
    [Theory]
    [InlineData(Rack.Low, 4, "Overdrive Injector System II")]
    [InlineData(Rack.Med, 3, "Tracking Computer II,Tracking Speed Script")]
    [InlineData(Rack.High, 3, "200mm AutoCannon II,Republic Fleet EMP S")]
    [InlineData(Rack.Rig, 3, "Small Trimark Armor Pump I")]
    [InlineData(Rack.Sub, 0, "Tengu Offensive - Accelerated Ejection Bay")]
    public void OverflowItemsAndChargesNeverEnterTheProgram(Rack rack, int capacity, string module)
    {
        var parsed = Eft.Parse(Shared.Data, $"[Rifter, test]\n{module}", SkillProfile.AllFive).Fit!;
        var m = parsed.Modules[0];
        Assert.Equal(rack, m.Rack);
        var valid = parsed with { Modules = capacity > 0 ? [m with { Index = capacity - 1 }] : [] };
        var baseline = FitCompiler.Compile(Shared.Data, valid).Evaluate();
        var modules = valid.Modules.Concat([m with { Index = capacity }, m with { Index = capacity + 2 }]).ToList();
        var compiled = FitCompiler.Compile(Shared.Data, parsed with { Modules = modules });
        var result = compiled.Evaluate();
        var errors = result.Issues.Where(i => i.Code == "SLOT_OVERFLOW").ToList();
        Assert.Equal(modules.Skip(valid.Modules.Count).Select(FitInput.Path), errors.Select(i => i.Path));
        Assert.All(errors, i => Assert.Equal(IssueSeverity.Error, i.Severity));
        Assert.Equal(2, errors.Count);
        Assert.Equal(baseline.Stats.OrderBy(k => k.Key), result.Stats.OrderBy(k => k.Key));
        Assert.Equal(baseline.Items.Keys, result.Items.Keys);
        foreach (var path in baseline.Items.Keys)
            Assert.Equal(baseline.Items[path].OrderBy(k => k.Key), result.Items[path].OrderBy(k => k.Key));
        foreach (var extra in modules.Skip(valid.Modules.Count))
        {
            var path = FitInput.Path(extra);
            Assert.DoesNotContain(compiled.Items, i => i.Path == path || i.Path == path + "/charge");
        }
        Assert.All(compiled.Edges, e => Assert.Contains(compiled.Items[e.SourceItem].Path, baseline.Items.Keys
            .Cast<string?>().Append(null))); // Every explanation source is retained (skills have no path).
        if (capacity > 0) Assert.Contains(FitInput.Path(valid.Modules[0]), result.Items.Keys);
    }

    [Fact]
    public void SubsystemsSupplyCapacityBeforeModulesAreSelectedAndOverflowCannotSupplySlots()
    {
        const string eft = "[Tengu, test]\nTracking Computer II,Tracking Speed Script\n"
            + "Tengu Core - Electronic Efficiency Gate\nTengu Defensive - Supplemental Screening\n"
            + "Tengu Offensive - Accelerated Ejection Bay\nTengu Propulsion - Fuel Catalyst";
        var fit = Eft.Parse(Shared.Data, eft, SkillProfile.AllFive).Fit!;
        var modules = fit.Modules.Select(m => m.Rack == Rack.Med ? m with { Index = 6 } : m).ToList();
        var baseline = FitCompiler.Compile(Shared.Data, fit with { Modules = modules }).Evaluate();
        Assert.DoesNotContain(baseline.Issues, i => i.Code == "SLOT_OVERFLOW");
        Assert.Equal(7, baseline.Attribute("ship", 13));
        Assert.Equal(7, baseline.Stats["slots.med"]);
        modules.Add(modules[1] with { Index = 5 }); // Hull maxSubSystems is 5 in the pinned SDE.
        modules.Add(modules[0] with { Index = 7 });
        var result = FitCompiler.Compile(Shared.Data, fit with { Modules = modules }).Evaluate();
        Assert.Equal(["med:7", "sub:5"], result.Issues.Where(i => i.Code == "SLOT_OVERFLOW").Select(i => i.Path));
        Assert.Equal(baseline.Stats.OrderBy(k => k.Key), result.Stats.OrderBy(k => k.Key));
        Assert.Equal(baseline.Items.Keys, result.Items.Keys);
    }
}
