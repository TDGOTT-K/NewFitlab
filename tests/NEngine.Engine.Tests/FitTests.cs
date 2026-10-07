using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

/// <summary>Pipeline mechanics that cases do not pin down. Attribute values are covered by ./ne.ps1 check.</summary>
public sealed class FitTests(ITestOutputHelper output)
{
    private const string Rifter = """
        [Rifter, test]
        Damage Control II
        [Empty Low slot]
        Overdrive Injector System II /offline

        1MN Afterburner II
        Medium Shield Extender II

        200mm AutoCannon II,Republic Fleet EMP S

        Hobgoblin II x2
        """;

    [Fact]
    public void EftAssignsRacksBySlotEffectAndCountsEmptySlots()
    {
        var parsed = Eft.Parse(Shared.Data, Rifter, SkillProfile.AllFive);
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit!;
        Assert.Equal(["low:0", "low:2", "med:0", "med:1", "high:0"], fit.Modules.Select(FitInput.Path));
        Assert.Equal(ModuleState.Offline, fit.Modules[1].State);
        Assert.NotNull(fit.Modules[4].ChargeTypeId);
        Assert.Equal(2, Assert.Single(fit.Drones).Count);
        Assert.DoesNotContain(FitCompiler.Compile(Shared.Data, fit).Items, i => i.Kind == ItemKind.Mode);
    }

    [Theory]
    [InlineData("Confessor", 34319)]
    [InlineData("Svipul", 34564)]
    [InlineData("Jackdaw", 35676)]
    [InlineData("Hecate", 35686)]
    public void DefaultTacticalModeIsAnOutputItemAndModifierSource(string hull, int modeTypeId)
    {
        var fit = Eft.Parse(Shared.Data, $"[{hull}, test]", SkillProfile.AllFive).Fit!;
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        var mode = Assert.Single(compiled.Items, i => i.Kind == ItemKind.Mode);
        Assert.Equal(modeTypeId, mode.TypeId);
        Assert.Equal("mode", mode.Path);
        Assert.Contains("mode", compiled.Evaluate().Items.Keys);
        Assert.Contains(compiled.Edges, e => e.SourceItem == mode.Index);
    }

    [Fact]
    public void ActivatingAPropModAddsMassAndSpeedAndOfflineModulesDoNothing()
    {
        var fit = Eft.Parse(Shared.Data, Rifter, SkillProfile.AllFive).Fit!;
        var online = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        var active = FitCompiler.Compile(Shared.Data, fit with
        {
            Modules = fit.Modules
                .Select(m => m.Rack == Rack.Med && m.Index == 0 ? m with { State = ModuleState.Active } : m)
                .ToList(),
        }).Evaluate();
        Assert.True(active.Stats["speed.max"] > 2 * online.Stats["speed.max"]); // exact values: case act-rifter-ab
        Assert.True(active.Attribute("ship", 4) > online.Attribute("ship", 4)); // mass
        // The offline overdrive must not raise base speed: Rifter 365 m/s, with Navigation V +25% and nothing else.
        Assert.Equal(365 * 1.25, online.Stats["speed.max"], 9);
    }

    [Fact]
    public void ReportsEveryOverloadInsteadOfTheFirst()
    {
        var text = "[Rifter, heavy]\n" + string.Concat(Enumerable.Repeat("Large Shield Extender II\n", 4))
            + "\n" + string.Concat(Enumerable.Repeat("1400mm Howitzer Artillery II\n", 3));
        var fit = Eft.Parse(Shared.Data, text, SkillProfile.AllFive).Fit!;
        var result = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        var codes = result.Issues.Select(i => i.Code).ToHashSet();
        Assert.Contains("CPU_OVERLOAD", codes);
        Assert.Contains("POWER_OVERLOAD", codes);
        Assert.Contains("SLOT_OVERFLOW", codes); // four mids on a three-mid hull
        Assert.True(result.Stats["ehp.omni"] > 0); // still computed
    }

    [Fact]
    public void HullEnergizerEdgesPreserveEffectAndAttributeSources()
    {
        var parsed = Eft.Parse(Shared.Data, "[Revelation, test]\nCapital Emergency Hull Energizer I",
            SkillProfile.AllFive).Fit!;
        var active = parsed with { Modules = [parsed.Modules[0] with { State = ModuleState.Active }] };
        var compiled = FitCompiler.Compile(Shared.Data, active);
        var edges = compiled.Edges.Where(e => e.EffectId == 6484).ToList();
        Assert.Equal([113, 111, 109, 110], edges.Select(e => e.Target.Attribute));
        Assert.Equal([974, 975, 976, 977], edges.Select(e => e.Source.Attribute));
        Assert.All(edges, e => Assert.Equal(compiled.Items.Single(i => i.Path == "ship").Index, e.Target.Item));
        Assert.All(edges, e => Assert.Equal(compiled.Items.Single(i => i.Path == "low:0").Index, e.Source.Item));
        Assert.All(edges, e => Assert.Equal(ModifierOperation.PostMultiply, e.Operation));
    }

    [Theory]
    [InlineData("Reactive Armor Hardener")]
    [InlineData("Xarasier Reactive Armor Hardener")]
    public void ReactiveArmorEdgesPreserveEffectAndAttributeSources(string module)
    {
        var fit = Eft.Parse(Shared.Data, $"[Vexor, test]\n{module}", SkillProfile.AllFive).Fit!;
        var active = fit with { Modules = [fit.Modules[0] with { State = ModuleState.Active }] };
        var compiled = FitCompiler.Compile(Shared.Data, active);
        var edges = compiled.Edges.Where(e => e.EffectId == 4928).ToList();
        Assert.Equal([267, 268, 269, 270], edges.Select(e => e.Source.Attribute));
        Assert.All(edges, e => Assert.Equal(e.Source.Attribute, e.Target.Attribute));
        Assert.All(edges, e => Assert.Equal(compiled.Items.Single(i => i.Path == "ship").Index, e.Target.Item));
        Assert.All(edges, e => Assert.Equal(compiled.Items.Single(i => i.Path == "low:0").Index, e.Source.Item));
        Assert.All(edges, e => Assert.Equal(ModifierOperation.PreMultiply, e.Operation));
    }

    [Fact]
    public void CompilingAFitIsFast()
    {
        var data = Shared.Data; // Static loading and EFT parsing stay outside the timed region.
        var fit = Eft.Parse(data, Rifter, SkillProfile.AllFive).Fit!;
        var result = FitBenchmark.Measure(data, fit);
        output.WriteLine($"Compile + Evaluate: median={result.MedianMilliseconds:F3} ms/fit " +
            $"over {FitBenchmark.MeasurementFits} fits; limit={FitBenchmark.MaximumMilliseconds} ms");
        Assert.True(result.Passed, $"median={result.MedianMilliseconds:F3} ms/fit");
    }

    [Theory]
    [InlineData(0, -1, 9)]
    [InlineData(0, 1, 5)]
    [InlineData(0, 2, 5)]
    [InlineData(1, -1, 4)]
    [InlineData(2, -1, 2)]
    [InlineData(5, 0, 4)]
    [InlineData(5, 1, 0)]
    [InlineData(5, 2, 0)]
    [InlineData(5, -1, 0)]
    public void DirectSkillWarningsPreserveOrderAndNumerics(int defaultLevel, int explicitLevel, int count)
    {
        var profile = explicitLevel < 0 ? new SkillProfile(new Dictionary<int, int>(), defaultLevel)
            : new SkillProfile(new Dictionary<int, int> { [11084] = explicitLevel }, defaultLevel);
        var parsed = Eft.Parse(Shared.Data, "[Rifter, skills]\n200mm AutoCannon II,Hail S\n" +
            "200mm AutoCannon II,Hail S /offline\nHobgoblin II x1", profile);
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit!;
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        var result = compiled.Evaluate();
        var warnings = result.Issues.Where(i => i.Code == "SKILL_REQUIREMENT").ToArray();
        (string Path, int Skill, int Level)[] direct =
        [
            ("ship", 3329, 1), ("high:0", 3302, 5), ("high:0", 3300, 2), ("high:0", 11084, 1),
            ("high:0/charge", 11084, 1), ("high:1", 3302, 5), ("high:1", 3300, 2),
            ("high:1", 11084, 1), ("high:1/charge", 11084, 1),
        ];
        var expected = direct.Where(r => profile.Level(r.Skill) < r.Level).Select(r =>
            new FitIssue(IssueSeverity.Warning, "SKILL_REQUIREMENT", r.Path,
                $"skill {r.Skill} ({Shared.Data.Name(Shared.Data.Type(r.Skill))}): " +
                $"required level {r.Level}, actual level {profile.Level(r.Skill)}"));
        Assert.Equal(count, warnings.Length);
        Assert.Equal(expected, warnings);
        Assert.Equal(warnings, FitCompiler.Compile(Shared.Data, fit).Evaluate().Issues
            .Where(i => i.Code == "SKILL_REQUIREMENT"));
        var prior = new CompiledFit(compiled.Data, compiled.Items, compiled.Edges,
            (Dictionary<ItemAttribute, int>)compiled.Slots, compiled.Program, []).Evaluate();
        Assert.Equal(prior.Items.Keys, result.Items.Keys);
        foreach (var (path, attributes) in prior.Items)
            Assert.Equal(attributes.Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))),
                result.Items[path].Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))));
        Assert.Equal(prior.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))),
            result.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))));
    }

    [Fact]
    public void FitGateIgnoresIsolatedStallsButRejectsConsistentlySlowFits()
    {
        var times = new double[FitBenchmark.MeasurementFits];
        Array.Fill(times, 6);
        times[0] = 500;
        var result = new FitBenchmarkResult(times);
        Assert.Equal(6, result.MedianMilliseconds);
        Assert.True(result.Passed);
        Array.Fill(times, 10.001);
        times[0] = 1;
        Assert.False(new FitBenchmarkResult(times).Passed);
    }

    [Theory]
    [InlineData(9.999, true)]
    [InlineData(10, false)]
    [InlineData(10.001, false)]
    public void FitGateKeepsTheStrictTenMillisecondLimit(double median, bool passed) =>
        Assert.Equal(passed, new FitBenchmarkResult([median + 1, median - 1]).Passed);
}
