using System.Diagnostics;
using NEngine.Data;
using NEngine.Data.Import;

// Usage: import <sde.zip> <build> <out.bin>   |   stats <file.bin>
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
Console.Error.WriteLine("usage: import <sde.zip> <build> <out.bin> | stats <file.bin>");
return 2;
