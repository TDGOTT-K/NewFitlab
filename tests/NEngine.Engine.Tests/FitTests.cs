using System.Diagnostics;
using System.Globalization;
using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

/// <summary>Pipeline mechanics that cases do not pin down. Attribute values are covered by ./ne.ps1 check.</summary>
[Collection(typeof(FitPerformanceCollection))]
public sealed class FitTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("missile-kestrel-active", false)]
    [InlineData("missile-kestrel-active", true)]
    [InlineData("missile-kestrel-states", false)]
    [InlineData("missile-kestrel-states", true)]
    public void MissingFoldCarrierKeepsRealChargeReferences(string id, bool disputed)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        const string path = "high:0/charge";
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        var fit = FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
        var refs = new[] { "pyfa", "legacy" }.Select(s =>
            (s, CaseFiles.ReadReference(root, s, id)!, CaseFiles.ReadQuirks(root, s))).ToArray();
        Assert.Equal(0, refs[0].Item2.Items[path][116]);
        Assert.True(refs[0].Item2.Items[path][118] > 0);
        if (disputed) refs[1].Item2.Items[path][118] += 100;
        var comparer = new Comparer(Shared.Data, CaseFiles.ReadTolerance(root), []);
        var result = fit.Evaluate();
        var baseline = comparer.Judge(fit, result, refs);
        Assert.Empty(baseline.Mismatches);
        Assert.Equal(disputed ? 1 : 0, baseline.Disputes.Count(f => f.Target?.Attribute == 118));
        var damage = result.Items[path][118];
        result.Items[path][118] = damage + 1;
        if (!disputed) Assert.Contains(comparer.Judge(fit, result, refs).Mismatches, f => f.Target?.Attribute == 118);
        result.Items[path][118] = damage;
        var carrier = refs[0].Item3.Fold!.FactorPath;
        Assert.True(((Dictionary<string, Dictionary<int, double>>)result.Items).Remove(carrier));
        var outcome = comparer.Judge(fit, result, refs);
        Assert.Equal(disputed ? 3 : 4, outcome.Mismatches.Count(f => f.Detail.StartsWith(path, StringComparison.Ordinal)
            && f.Detail.Contains("missing item " + carrier, StringComparison.Ordinal)));
        Assert.DoesNotContain(carrier, result.Items.Keys);
        Assert.Equal((baseline.Gaps, baseline.Disputes.Count), (outcome.Gaps, outcome.Disputes.Count));
        Assert.Equal(baseline.Disputes.Select(f => (f.Cluster, f.Detail.Split(" pyfa=")[1])),
            outcome.Disputes.Select(f => (f.Cluster, f.Detail.Split(" pyfa=")[1])));
        foreach (var source in new[] { "pyfa", "legacy" })
            Assert.Equal(baseline.Agreement[source].Total, outcome.Agreement[source].Total);
        ((Dictionary<string, Dictionary<int, double>>)result.Items).Remove(path);
        if (!disputed) Assert.Contains(comparer.Judge(fit, result, refs).Mismatches,
            f => f.Detail.StartsWith(path, StringComparison.Ordinal) && f.Detail.Contains("missing item"));
    }

    [Theory]
    [InlineData("ship", 208, false, false, 1)]
    [InlineData("ship", 600, false, false, 1)]
    [InlineData("ship", 37, false, false, 1)]
    [InlineData("ship", 208, true, false, 0)]
    [InlineData("ship", 208, false, true, 0)]
    [InlineData("rig:0", 208, false, false, 0)]
    public void ComparerDistinguishesMissingItems(string path, int attribute, bool sparse, bool disputed, int fails)
    {
        var input = Eft.Parse(Shared.Data, "[Rifter, check]\nMedium Core Defense Field Extender I",
            SkillProfile.AllFive).Fit!;
        var fit = FitCompiler.Compile(Shared.Data, input);
        var result = fit.Evaluate();
        var expected = result.Items["ship"].GetValueOrDefault(attribute, Shared.Data.Attribute(attribute).DefaultValue);
        if (sparse) result.Items[path].Remove(attribute);
        else ((Dictionary<string, Dictionary<int, double>>)result.Items).Remove(path);
        var q = new Quirks(false, [], [], [], [], null, null, []);
        var refs = new[] { "pyfa", "legacy" }.Select((source, index) => (source, new Reference(source,
            new() { [path] = new() { [attribute] = expected + (disputed ? index * 10 : 0) } }, [], []), q)).ToArray();
        var outcome = new Comparer(Shared.Data, new(1e-9, []), []).Judge(fit, result, refs);
        Assert.Equal((fails, disputed ? 1 : 0), (outcome.Mismatches.Count, outcome.Disputes.Count));
        if (fails > 0) Assert.Contains("ours=missing (missing item)", Assert.Single(outcome.Mismatches).Detail);
        foreach (var source in new[] { "pyfa", "legacy" })
            Assert.Equal((sparse ? 1 : 0, path == "ship" && !disputed ? 1 : 0), outcome.Agreement[source]);
    }

    [Theory]
    [InlineData("speed.max", true, true, false, false, 1)]
    [InlineData("dps.total", true, true, false, false, 1)]
    [InlineData("speed.max", true, false, false, false, 1)]
    [InlineData("speed.max", true, true, true, false, 0)]
    [InlineData("speed.max", false, true, false, false, 0)]
    [InlineData("speed.max", true, true, false, true, 0)]
    public void ComparerJudgesMissingStats(string stat, bool required, bool dual, bool disputed, bool present,
        int failures)
    {
        var input = Eft.Parse(Shared.Data, "[Rifter, check]", SkillProfile.AllFive).Fit!;
        var fit = FitCompiler.Compile(Shared.Data, input);
        var result = fit.Evaluate();
        var expected = result.Stats[stat];
        if (!present) Assert.True(((Dictionary<string, double>)result.Stats).Remove(stat));
        var q = new Quirks(false, [], [], [], [], null, null, []);
        var refs = new List<(string, Reference, Quirks)> { ("pyfa", new("pyfa", [],
            required ? new() { [stat] = expected } : [], []), q) };
        if (dual) refs.Add(("legacy", new("legacy", [], required ? new() { [stat] = expected +
            (disputed ? 10 : 0) } : [], []), q));
        var outcome = new Comparer(Shared.Data, new(1e-9, []), []).Judge(fit, result, refs);
        Assert.Equal(failures, outcome.Mismatches.Count);
        Assert.Equal(disputed ? 1 : 0, outcome.Disputes.Count);
        if (failures > 0) Assert.Contains("missing statistic", Assert.Single(outcome.Mismatches).Detail);
        Assert.Equal((present ? 1 : 0, required && !disputed ? 1 : 0), outcome.Agreement["pyfa"]);
    }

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

    [Theory]
    [InlineData("Rifter", "Light Missile Launcher II,Scourge Fury Light Missile")]
    [InlineData("Damavik", "Light Entropic Disintegrator I,Baryon Exotic Plasma S")]
    [InlineData("Skybreaker", "Small Vorton Projector I,GalvaSurge Condenser Pack S")]
    public void ActiveNonConventionalWeaponsAndDronesDoNotEnterTurretOutput(string hull, string weapon)
    {
        var fit = Eft.Parse(Shared.Data, $"[{hull}, scope]\n{weapon}\nHobgoblin II x1",
            SkillProfile.AllFive).Fit!;
        fit = fit with { Modules = [fit.Modules[0] with { State = ModuleState.Active }],
            Drones = [fit.Drones[0] with { Active = 1 }] };
        var result = FitCompiler.Compile(Shared.Data, fit).Evaluate();
        Assert.Contains("high:0/charge", result.Items.Keys);
        Assert.Equal(0, result.Stats["dps.turret"]);
        Assert.Equal(0, result.Stats["volley.turret"]);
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
        output.WriteLine($"Compile + Evaluate: trimmed mean={result.TrimmedMeanMilliseconds:F3} ms/fit " +
            $"retained max={result.RetainedMaximumMilliseconds:F3} ms/fit " +
            $"over {FitBenchmark.MeasurementFits} fits; limit={FitBenchmark.MaximumMilliseconds} ms");
        Assert.True(result.Passed, $"retained max={result.RetainedMaximumMilliseconds:F3} ms/fit");
    }

    [Fact]
    public async Task FirstFitCompilationMeetsStartupLimit()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var executable = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!,
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        start.ArgumentList.Add(Path.Combine(root, "tools/NEngine.FitBench/bin/Release/net10.0/NEngine.FitBench.dll"));
        using var process = Process.Start(start)!;
        var cancellation = TestContext.Current.CancellationToken;
        var stdout = process.StandardOutput.ReadToEndAsync(cancellation);
        var stderr = process.StandardError.ReadToEndAsync(cancellation);
        await process.StandardInput.WriteAsync(Rifter.AsMemory(), cancellation);
        process.StandardInput.Close();
        await process.WaitForExitAsync(cancellation);
        Assert.Equal("", await stderr);
        Assert.Equal(0, process.ExitCode);
        var milliseconds = double.Parse(await stdout, CultureInfo.InvariantCulture);
        output.WriteLine($"First Compile + Evaluate: {milliseconds:F3} ms; " +
            $"limit={FitBenchmark.MaximumFirstMilliseconds} ms (fresh default-runtime process)");
        var directory = Environment.GetEnvironmentVariable("NENGINE_DIAGNOSTICS_DIR");
        if (milliseconds >= FitBenchmark.MaximumFirstMilliseconds && directory is not null) {
            var log = Path.Combine(directory, $"benchmark-{process.Id}.log");
            if (File.Exists(log)) output.WriteLine(await File.ReadAllTextAsync(log, cancellation));
        }
        Assert.True(milliseconds >= 0 && milliseconds < FitBenchmark.MaximumFirstMilliseconds,
            $"first compile={milliseconds:F3} ms");
    }

    [Theory]
    [InlineData(587, 31788, 31790)]
    [InlineData(626, 31790, 26088)]
    [InlineData(638, 26088, 31792)]
    [InlineData(19720, 31792, 31788)]
    [InlineData(35832, 37146, 37258)]
    [InlineData(35833, 37258, 37178)]
    [InlineData(35834, 37178, 37146)]
    public void RigSizesAdmitMatchesAndRejectMismatches(int hull, int matching, int mismatching)
    {
        var fit = new FitInput(hull, [new(Rack.Rig, 0, matching, ModuleState.Online)], [], [], [],
            SkillProfile.AllFive);
        Assert.Contains(FitCompiler.Compile(Shared.Data, fit).Items, i => i.Path == "rig:0");
        fit = fit with { Modules = [new(Rack.Rig, 0, mismatching, ModuleState.Offline)] };
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        var issue = Assert.Single(compiled.Issues, i => i.Code == "RIG_SIZE_MISMATCH");
        Assert.Equal((IssueSeverity.Error, "rig:0"), (issue.Severity, issue.Path));
        var result = compiled.Evaluate();
        Assert.DoesNotContain(result.Items.Keys, p => p == "rig:0");
        if (hull is 35832 or 35833 or 35834)
            Assert.DoesNotContain("warp.speed_au_s", result.Stats.Keys);
    }

    [Fact]
    public void RejectedRigsLeaveValidPathsStatsAndExplanationsUnchanged()
    {
        var fit = Eft.Parse(Shared.Data, "[Rifter, rigs]\nSmall Core Defense Field Extender I\n" +
            "Medium Core Defense Field Extender I\nSmall Core Defense Field Extender I\n" +
            "Large Core Defense Field Extender I\n200mm AutoCannon II,Hail S", SkillProfile.AllFive).Fit!;
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        var baseline = FitCompiler.Compile(Shared.Data, fit with
            { Modules = fit.Modules.Where(m => m.Rack != Rack.Rig || m.Index % 2 == 0).ToArray() });
        var result = compiled.Evaluate();
        var expected = baseline.Evaluate();
        Assert.Equal(["rig:1", "rig:3"], result.Issues.Where(i => i.Code == "RIG_SIZE_MISMATCH")
            .Select(i => i.Path));
        Assert.Equal(expected.Items.Keys, result.Items.Keys);
        foreach (var (path, attributes) in expected.Items) Assert.Equal(attributes, result.Items[path]);
        Assert.Equal(expected.Stats, result.Stats);
        Assert.Equal(100, result.Stats["calibration.used"]);
        Assert.Equal(baseline.Items.Select(i => (i.Index, i.Path, i.TypeId, i.Other)),
            compiled.Items.Select(i => (i.Index, i.Path, i.TypeId, i.Other)));
        Assert.Equal(baseline.Edges.Select(e => e with { Formula = null }),
            compiled.Edges.Select(e => e with { Formula = null }));
        Assert.Equal(baseline.Edges.SelectMany(e => e.Formula ?? []),
            compiled.Edges.SelectMany(e => e.Formula ?? []));
        Assert.Equal(baseline.Slots, compiled.Slots);
        Assert.Equal(compiled.Issues, FitCompiler.Compile(Shared.Data, fit).Issues);
    }

    [Theory]
    [InlineData(0, -1, 14)]
    [InlineData(0, 1, 7)]
    [InlineData(0, 2, 7)]
    [InlineData(1, -1, 6)]
    [InlineData(2, -1, 4)]
    [InlineData(5, 0, 9)]
    [InlineData(5, 1, 2)]
    [InlineData(0, 5, 5)]
    [InlineData(0, 6, 5)]
    [InlineData(5, -1, 0)]
    public void DirectSkillWarningsPreserveOrderAndNumerics(int defaultLevel, int explicitLevel, int count)
    {
        var profile = explicitLevel < 0 ? new SkillProfile(new Dictionary<int, int>(), defaultLevel)
            : new SkillProfile(new[] { 11084, 24241, 12486, 3436, 3411, 3405 }
                .ToDictionary(skill => skill, _ => explicitLevel), defaultLevel);
        var parsed = Eft.Parse(Shared.Data, "[Rifter, skills]\n200mm AutoCannon II,Hail S\n" +
            "200mm AutoCannon II,Hail S /offline\nHobgoblin II x1", profile);
        Assert.Empty(parsed.Errors);
        var fit = parsed.Fit! with { Implants = [9899, 9899], Boosters = [9950, 9950],
            Drones = [new(0, 2456, 1, explicitLevel < 0 ? 0 : 1), new(-1, 2456, 1),
                new(7, 2456, -1), new(0, 2456, 1)] };
        var compiled = FitCompiler.Compile(Shared.Data, fit);
        var result = compiled.Evaluate();
        var warnings = result.Issues.Where(i => i.Code == "SKILL_REQUIREMENT").ToArray();
        (string Path, int Skill, int Level)[] direct =
        [
            ("ship", 3329, 1), ("high:0", 3302, 5), ("high:0", 3300, 2), ("high:0", 11084, 1),
            ("high:0/charge", 11084, 1), ("high:1", 3302, 5), ("high:1", 3300, 2),
            ("high:1", 11084, 1), ("high:1/charge", 11084, 1),
            ("drone:0", 24241, 5), ("drone:0", 12486, 1), ("drone:0", 3436, 5),
            ("implant:0", 3411, 1), ("booster:0", 3405, 1),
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
            (Dictionary<ItemAttribute, int>)compiled.Slots, compiled.Program, [], compiled.Layout).Evaluate();
        Assert.Equal(prior.Items.Keys, result.Items.Keys);
        foreach (var (path, attributes) in prior.Items)
            Assert.Equal(attributes.Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))),
                result.Items[path].Select(a => (a.Key, BitConverter.DoubleToInt64Bits(a.Value))));
        Assert.Equal(prior.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))),
            result.Stats.Select(s => (s.Key, BitConverter.DoubleToInt64Bits(s.Value))));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(2, 5.95, false)]
    [InlineData(10, 45.55, false)]
    [InlineData(21, 100, false)]
    public void FitGateIgnoresOneStallButRejectsRepeatedSlowFits(int slowSamples, double mean, bool passed)
    {
        var times = new double[FitBenchmark.MeasurementFits];
        Array.Fill(times, 1);
        Array.Fill(times, 100, 0, slowSamples);
        var result = new FitBenchmarkResult(times);
        Assert.Equal(mean, result.TrimmedMeanMilliseconds, 9);
        Assert.Equal(passed, result.Passed);
    }

    [Theory]
    [InlineData(9.999, true)]
    [InlineData(10, false)]
    [InlineData(10.001, false)]
    public void FitGateKeepsTheStrictTenMillisecondLimit(double mean, bool passed) =>
        Assert.Equal(passed, new FitBenchmarkResult([mean + 1, mean]).Passed);
}
[CollectionDefinition(DisableParallelization = true)]
public sealed class FitPerformanceCollection;
