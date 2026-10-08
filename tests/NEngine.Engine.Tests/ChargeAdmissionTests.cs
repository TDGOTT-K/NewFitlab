using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ChargeAdmissionTests
{
    [Theory]
    [InlineData("125mm Gatling AutoCannon I,EMP S")]
    [InlineData("150mm Light AutoCannon II,Barrage S")]
    [InlineData("125mm Railgun I,Antimatter Charge S")]
    [InlineData("Gatling Pulse Laser I,Multifrequency S")]
    [InlineData("Sensor Booster II,Scan Resolution Script")]
    [InlineData("Small Capacitor Booster II,Cap Booster 200")]
    [InlineData("Small Ancillary Shield Booster,Cap Booster 25")]
    [InlineData("Light Missile Launcher I,Scourge Light Missile")]
    public void CompatibleChargesLinkBothWaysIncludingOfflineModules(string module)
    {
        foreach (var suffix in new[] { "", " /offline" })
        {
            var fit = Eft.Parse(Shared.Data, "[Rifter, charge]\n" + module + suffix, SkillProfile.AllFive).Fit!;
            var compiled = FitCompiler.Compile(Shared.Data, fit);
            Assert.DoesNotContain(compiled.Issues, i => i.Severity == IssueSeverity.Error);
            var charge = Assert.Single(compiled.Items, i => i.Kind == ItemKind.Charge);
            Assert.Equal(charge.Index, compiled.Items[charge.Other].Other);
            Assert.Contains(charge.Path!, compiled.Evaluate().Items.Keys);
        }
    }

    [Theory]
    [InlineData(ModuleState.Online)]
    [InlineData(ModuleState.Offline)]
    public void RejectedChargesMatchUnloadedFitsAndKeepLaterIndexesDense(ModuleState state)
    {
        var fit = Eft.Parse(Shared.Data, "[Rifter, charges]\n125mm Gatling AutoCannon I,EMP M\n" +
            "125mm Gatling AutoCannon I,Antimatter Charge S\nSensor Booster II,Tracking Speed Script\n" +
            "150mm Light AutoCannon II,Barrage S\nSmall Capacitor Booster II", SkillProfile.AllFive).Fit!;
        fit = fit with { Modules = fit.Modules.Select(m => m with { State = state }).ToArray() };
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        var baseline = FitCompiler.Compile(Shared.Data, fit with
            { Modules = fit.Modules.Select((m, i) => i < 3 ? m with { ChargeTypeId = null } : m).ToArray() });
        Assert.Equal(new (string, string?)[] { ("CHARGE_SIZE_MISMATCH", "high:0/charge"),
            ("CHARGE_GROUP_MISMATCH", "high:1/charge"), ("CHARGE_GROUP_MISMATCH", "med:0/charge") },
            compiled.Issues.Where(i => i.Severity == IssueSeverity.Error).Select(i => (i.Code, i.Path)));
        Assert.Contains("size 2, module 484: size 1", compiled.Issues[0].Message);
        Assert.Contains("charge 222: group 85", compiled.Issues[1].Message);
        Assert.Equal(compiled.Issues, FitCompiler.Compile(Shared.Data, fit).Issues);
        Assert.Equal(Enumerable.Range(0, compiled.Items.Count), compiled.Items.Select(i => i.Index));
        Assert.Equal(baseline.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)),
            compiled.Items.Select(i => (i.Index, i.Kind, i.Path, i.TypeId, i.State, i.Other)));
        Assert.All(compiled.Items.Where(i => i.Kind == ItemKind.Module && i.Path != "high:2"),
            i => Assert.Equal(-1, i.Other));
        Assert.Equal(baseline.Slots, compiled.Slots);
        Assert.Equal(baseline.Edges.Select(e => e with { Formula = null }),
            compiled.Edges.Select(e => e with { Formula = null }));
        Assert.Equal(baseline.Edges.SelectMany(e => e.Formula ?? []),
            compiled.Edges.SelectMany(e => e.Formula ?? []));
        var expected = baseline.Evaluate();
        var actual = compiled.Evaluate();
        Assert.Equal(expected.Items.Keys, actual.Items.Keys);
        foreach (var (path, attributes) in expected.Items)
            Assert.Equal(attributes.Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))),
                actual.Items[path].Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))));
        Assert.Equal(expected.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))),
            actual.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))));
    }
}
