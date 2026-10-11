using NEngine.Check;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class OfflineTurretRangeComparerTests
{
    [Fact]
    public void CapturedOfflineRangePreservesFailuresGapsAndScope()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/turret-rifter-states.json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, c.Skills).Fit!, c.States, c.DroneActive));
        var actual = fit.Evaluate();
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
        {
            var r = CaseFiles.ReadReference(root, s, c.Id)!;
            return (s, r with { Items = new() { ["high:0"] = r.Items["high:0"],
                ["high:1"] = r.Items["high:1"], ["high:2"] = r.Items["high:2"] } },
                CaseFiles.ReadQuirks(root, s));
        }).ToArray();
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var items = Assert.IsType<List<FitItem>>(fit.Items);
        var module = items.Single(i => i.Path == "high:0");
        var charge = items[module.Other];
        Assert.Equal(1500, actual.Items["high:0"][54]);
        Assert.Equal(750, actual.Items["high:1"][54]); Assert.Equal(750, actual.Items["high:2"][54]);
        Assert.DoesNotContain(fit.Edges, e => e.SourceItem == charge.Index
            && Shared.Data.Effect(e.EffectId).Category == NEngine.Data.EffectCategory.Passive);
        Assert.Contains(fit.Edges, e => e.EffectId == 596 && fit.Items[e.SourceItem].Path == "high:1/charge");
        Assert.Contains(fit.Edges, e => e.EffectId == 596 && fit.Items[e.SourceItem].Path == "high:2/charge");
        Assert.IsType<List<Edge>>(fit.Edges).RemoveAll(e => e.EffectId == 596);
        var baseline = comparer.Judge(fit, actual, refs);
        Assert.Empty(baseline.Mismatches); Assert.Empty(baseline.Disputes);
        Assert.Contains("pyfa=1500 legacy=750", Assert.Single(baseline.Adjudications).Detail);
        Assert.Equal(0, baseline.Agreement["pyfa"].Total - baseline.Agreement["pyfa"].Agree);
        Assert.Equal(1, baseline.Agreement["legacy"].Total - baseline.Agreement["legacy"].Agree);
        Assert.Equal(refs[0].Item2.Stats["dps.turret"], actual.Stats["dps.turret"], 9);
        refs[0].Item2.Items["high:0"][54] = 1600; actual.Items["high:0"][54] = 1600;
        Assert.Empty(comparer.Judge(fit, actual, refs).Mismatches);
        refs[0].Item2.Items["high:0"][54] = 1500; actual.Items["high:0"][54] = 750;
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 54);
        actual.Items["high:0"].Remove(54);
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 54);
        actual.Items["high:0"][54] = 1500;
        var outputs = Assert.IsType<Dictionary<string, Dictionary<int, double>>>(actual.Items);
        var output = outputs["high:0"]; outputs.Remove("high:0");
        Assert.Contains(comparer.Judge(fit, actual, refs).Mismatches, f => f.Target?.Attribute == 54);
        outputs["high:0"] = output;
        refs[0].Item2.Items["high:0"].Remove(54);
        Assert.Equal(baseline.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        refs[1].Item2.Items["high:0"].Remove(54);
        Assert.Equal(baseline.Gaps + 1, comparer.Judge(fit, actual, refs).Gaps);
        var missing = comparer.Judge(fit, actual, refs);
        Assert.Empty(missing.Mismatches); Assert.Empty(missing.Disputes);
        Assert.Contains("authority=missing pyfa", Assert.Single(missing.Adjudications).Detail);
        refs[0].Item2.Items["high:0"][54] = 1500; refs[1].Item2.Items["high:0"][54] = 750;
        refs[1].Item2.Items["high:0"][51] += 100;
        refs[1].Item2.Items["high:1"][54] += 100;
        var unrelated = comparer.Judge(fit, actual, refs);
        Assert.Contains(unrelated.Disputes, f => f.Target?.Attribute == 51);
        Assert.Contains(unrelated.Disputes, f => f.Target == new ItemAttribute(module.Index + 2, 54));
        foreach (var state in new[] { ModuleState.Online, ModuleState.Active, ModuleState.Overload })
        {
            items[module.Index] = module with { State = state };
            Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
        }
        foreach (var other in new[] { module with { Kind = ItemKind.Drone }, module with { Other = -1 },
            module with { GroupId = 56 } })
        {
            items[module.Index] = other;
            Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
        }
        items[module.Index] = module;
        Assert.True(Shared.Data.TryFindType("Scourge Fury Light Missile", out var missile));
        items[charge.Index] = charge with { TypeId = missile };
        Assert.Empty(comparer.Judge(fit, actual, refs).Adjudications);
    }
}
