using System.Diagnostics;
using NEngine.Data;
using NEngine.Data.Import;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;

// Usage: import <sde.zip> <build> <out.bin> | stats <file.bin> | coverage <out.json> | load-benchmark
if (args is ["load-benchmark"])
    return StaticLoadBenchmark.Run(Environment.CurrentDirectory, Console.Out);
if (args is ["coverage", var json])
{
    var data = StaticData.LoadDefault(Environment.CurrentDirectory);
    var entries = EffectCoverage.Generate(data);
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(json))!);
    using (var stream = File.Create(json)) EffectCoverageJson.Write(stream, data, entries);
    Console.WriteLine($"build {data.Build}: {entries.Count} distinct effects; " + string.Join("  ",
        EffectCoverageJson.Categories.Select(c =>
            $"{EffectCoverageJson.Name(c)} {entries.Count(e => e.Category == c)}")));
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
Console.Error.WriteLine("usage: import <sde.zip> <build> <out.bin> | stats <file.bin> | coverage <out.json> " +
    "| load-benchmark");
return 2;
