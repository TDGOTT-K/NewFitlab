using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace NEngine.Data;

/// <summary>Bounded full-library load gate; each sample owns newly deserialized tables and indexes.</summary>
internal static class StaticLoadBenchmark
{
    public const double MaximumMilliseconds = 1000;
    private const int Samples = 5;

    public static int Run(string root, TextWriter output)
    {
        using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "data", "source-lock.json")));
        var build = source.RootElement.GetProperty("buildNumber").GetInt32();
        var sha256 = source.RootElement.GetProperty("sha256").GetString()!;
        var path = Path.Combine(root, ".cache", "static", $"{build}.bin");
        output.WriteLine($"static_load build={build} source_sha256={sha256} binary_bytes={new FileInfo(path).Length}");
        output.WriteLine("timed scope=StaticData.Load(file): file read, all table deserialization, " +
            "ID/group/mutaplasmid indexes, plus first TryFindType to construct the full name index; " +
            "excludes download/import/build, validation and reporting");
        output.WriteLine("1 process warmup load, then 5 fresh loads in the same process; filesystem cache may " +
            "be warm from import/earlier reads; no cache eviction or controlled cold disk I/O; " +
            "normal GC, no forced collections");
        var warmup = Measure(path, build, sha256);
        output.WriteLine($"warmup_ms={warmup.Milliseconds:F3} loaded_data_valid={warmup.Valid}");
        var total = 0.0;
        var maximum = 0.0;
        var valid = warmup.Valid;
        for (var i = 0; i < Samples; i++)
        {
            var sample = Measure(path, build, sha256);
            total += sample.Milliseconds;
            maximum = Math.Max(maximum, sample.Milliseconds);
            valid &= sample.Valid;
            output.WriteLine($"sample={i + 1} load_ms={sample.Milliseconds:F3} loaded_data_valid={sample.Valid}");
        }
        var mean = total / Samples;
        var passed = Passes(mean, valid);
        output.WriteLine("validation=52999 types, 2867 attributes, 3417 effects, Rifter dogma/group/name lookup " +
            "and shieldCapacityBonusOnline typed modifier; pinned build/source identity");
        output.WriteLine($"static_load mean_ms={mean:F3} max_ms={maximum:F3} samples={Samples} " +
            $"limit_mean_ms={MaximumMilliseconds} loaded_data_valid={valid} result={(passed ? "PASS" : "FAIL")}");
        return passed ? 0 : 1;
    }

    private static (double Milliseconds, bool Valid) Measure(string path, int build, string sha256)
    {
        var start = Stopwatch.GetTimestamp();
        var data = StaticData.Load(path);
        var found = data.TryFindType("Rifter", out var id); // Includes the otherwise lazy name index.
        var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        return (elapsed, found && id == 587 && ValidData(data, build, sha256));
    }

    internal static bool Passes(double mean, bool valid) => valid && mean <= MaximumMilliseconds;

    internal static bool ValidData(StaticData data, int build, string sha256)
    {
        // Counts pin the complete imported SDE 3503375, rather than a subset carrying the same metadata.
        if (data.Build != build || data.SourceSha256 != sha256 || build != 3503375 ||
            data.Types.Length != 52999 || data.Attributes.Length != 2867 || data.Effects.Length != 3417)
            return false;
        ref readonly var rifter = ref data.Type(587);
        ref readonly var effect = ref data.Effect(21);
        var modifiers = data.Modifiers(effect);
        return rifter.CategoryId == 6 && data.Name(rifter) == "Rifter" &&
            data.TryGetGroup(rifter.GroupId, out var group) && group.CategoryId == 6 &&
            data.TryGetTypeAttribute(rifter, 263, out var shield) && shield > 0 &&
            data.Attribute(263).AttributeId == 263 && !data.TypeEffects(rifter).IsEmpty &&
            !data.RequiredSkills(rifter).IsEmpty && effect.Category == EffectCategory.Online &&
            modifiers.Length == 1 && modifiers[0] ==
                new Modifier(ModifierFunc.ItemModifier, ModifierDomain.Ship, 2, 263, 72, -1);
    }
}
