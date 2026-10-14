using System.Diagnostics;
using NEngine.Data;
using NEngine.Data.Import;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;

// Usage: import <sde.zip> <build> <out.bin> | stats <file.bin> | coverage [--check] [out.json] | load-benchmark
if (args is ["validate", var expectedBuild, var expectedSha])
{
    try
    {
        var data = StaticData.LoadDefault(Environment.CurrentDirectory);
        var pinnedBuild = int.Parse(expectedBuild, System.Globalization.CultureInfo.InvariantCulture);
        if (data.Build == pinnedBuild && data.SourceSha256 == expectedSha) return 0;
        var configured = Environment.GetEnvironmentVariable(StaticData.PathVariable);
        var path = Path.GetFullPath(configured ?? ".cache/static/current.bin");
        var source = configured is null ? "repo default" : StaticData.PathVariable;
        Console.Error.WriteLine($"Static data file '{path}' (source: {source}) does not match pinned SDE "
            + $"build {expectedBuild}, sha256 {expectedSha}. "
            + "Re-run import: $env:NENGINE_STATIC=$null; ./ne.ps1 data");
        return 1;
    }
    catch (Exception error) when (error is InvalidDataException or FileNotFoundException or DirectoryNotFoundException)
    {
        Console.Error.WriteLine(error.Message);
        return 1;
    }
}
if (args is ["load-benchmark"])
    return StaticLoadBenchmark.Run(Environment.CurrentDirectory, Console.Out);
if (args is ["coverage"] or ["coverage", _] or ["coverage", "--check", _])
{
    var check = args.Length > 1 && args[1] == "--check";
    var json = args.Length > (check ? 2 : 1) ? args[^1] : "data/effects-coverage.json";
    var data = StaticData.LoadDefault(Environment.CurrentDirectory);
    var entries = EffectCoverage.Generate(data);
    var types = StaticEffectCoverage.Types(data);
    if (check)
    {
        if (File.Exists(json))
        {
            using var inventory = File.OpenRead(json);
            if (EffectCoverageJson.IsFresh(inventory, data, entries, types, StaticEffectCoverage.Scope))
            {
                Console.WriteLine("Effects coverage inventory is fresh.");
                return 0;
            }
        }
        Console.Error.WriteLine($"Stale or missing effects inventory: {json}; run ./ne.ps1 data coverage.");
        return 1;
    }
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(json))!);
    using (var stream = File.Create(json))
        EffectCoverageJson.Write(stream, data, entries, types, StaticEffectCoverage.Scope);
    Console.WriteLine($"build {data.Build}: {entries.Count} distinct effects; " + string.Join("  ",
        EffectCoverageJson.Statuses.Select(s =>
            $"{EffectCoverageJson.Name(s)} {entries.Count(e => e.Status == s)}")));
    Console.WriteLine(Path.GetFullPath(json));
    return 0;
}
if (args is ["import", var zip, var build, var output])
{
    var clock = Stopwatch.StartNew();
    SdeImporter.Import(zip, int.Parse(build, System.Globalization.CultureInfo.InvariantCulture), output);
    Console.WriteLine($"imported build {build} to {output} in {clock.Elapsed.TotalSeconds:F1} s");
    return 0;
}
if (args is ["stats", var file])
{
    var clock = Stopwatch.StartNew();
    var data = StaticData.Load(file);
    var published = 0;
    foreach (var type in data.Types) if (type.Published) published++;
    Console.WriteLine($"build {data.Build}: {data.Types.Length} types ({published} published), "
        + $"{data.Attributes.Length} attributes, {data.Effects.Length} effects; loaded in "
        + $"{clock.Elapsed.TotalMilliseconds:F0} ms");
    return 0;
}
Console.Error.WriteLine("usage: import <sde.zip> <build> <out.bin> | stats <file.bin> "
    + "| coverage [--check] [out.json] | load-benchmark | validate <build> <sha256>");
return 2;
