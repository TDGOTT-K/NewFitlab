using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;

internal sealed record EmptyDroneFailure(string Type, string? Code, string Message, object? Details,
    object? Issues, string Exception);
internal sealed record EmptyDroneObserved(EveFitAnalysis? Analysis, object? Compile,
    EmptyDroneFailure? AnalyzeFailure, EmptyDroneFailure? CompileFailure, string Directory);

internal static class EmptyDroneObservation
{
    internal static readonly JsonSerializerOptions Options = new()
    { WriteIndented = false, Converters = { new BitsConverter() } };

    internal static EmptyDroneObserved Observe(WeaponFixture fixture, StaticDataFixture files,
        byte[] input, JsonArray controls, string name)
    {
        var directory = Path.Combine(StaticDataFixture.Root, "artifacts/T172", name, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
        File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
        Save(directory, "controls.json", controls);
        foreach (var (path, bytes) in files.Content)
        {
            var target = Path.Combine(directory, "files", path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.WriteAllBytes(target, bytes);
        }
        foreach (var path in System.IO.Directory.GetFiles(fixture.DirectoryPath, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(directory, "store", Path.GetRelativePath(fixture.DirectoryPath, path));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(path, target);
            Assert.Equal(Hash(path), Hash(target));
        }
        var before = Identity(fixture, files, input);
        Save(directory, "identity-before.json", before);
        using (var file = File.Create(Path.Combine(directory, "admission.json.gz")))
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
            JsonSerializer.Serialize(gzip, new { fixture.Data, fixture.Plan }, Options);
        EveFitAnalysis? analysis = null;
        var analyzeFailure = Run(() => analysis = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input))));
        object? compiled = null;
        var compileFailure = Run(() =>
        {
            var fit = new EveFitting(fixture.Store, useAnalysisCache: false)
                .Compile(Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input)));
            compiled = new { fit.Source, fit.GraphHash, fit.FitHash, fit.Analysis,
                ExportGraph = fit.ExportGraph(), EvaluateBase = fit.EvaluateBase() };
        });
        var observed = new EmptyDroneObserved(analysis, compiled, analyzeFailure, compileFailure, directory);
        Save(directory, "observed.json", observed);
        var after = Identity(fixture, files, input);
        Save(directory, "identity-after.json", after);
        Assert.Equal(JsonSerializer.Serialize(before, Options), JsonSerializer.Serialize(after, Options));
        return observed;
    }

    internal static EmptyDroneFailure? Run(Action action)
    {
        try { action(); return null; }
        catch (EngineException e) { return new(e.GetType().FullName!, e.Code, e.Message, e.Details, e.Issues,
            e.ToString()); }
        catch (OverflowException e) { return new(e.GetType().FullName!, null, e.Message, null, null, e.ToString()); }
    }

    private static object Identity(WeaponFixture fixture, StaticDataFixture files, byte[] input)
    {
        var core = typeof(EveFitting).Assembly.Location;
        Assert.Equal("6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f", Hash(core));
        Assert.Equal("e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852",
            Hash(Path.ChangeExtension(core, ".pdb")));
        return JsonSerializer.SerializeToNode(new
        {
            InputSha256 = StaticDataFixture.Hash(input), ManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
            PlanInputSha256 = fixture.Plan.InputSha256, fixture.Plan.Binding, fixture.Plan.SubsetSha256,
            fixture.Plan.SourceManifestSha256,
            Files = files.Content.OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => new { Path = p.Key, Bytes = p.Value.Length, Sha256 = StaticDataFixture.Hash(p.Value) }),
            Store = System.IO.Directory.GetFiles(fixture.DirectoryPath, "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal).Select(p => new { Path = p, Bytes = new FileInfo(p).Length,
                    Sha256 = Hash(p) }),
            Runtime = new[] { core, Path.ChangeExtension(core, ".pdb"), typeof(EmptyDroneObservation).Assembly.Location,
                Path.ChangeExtension(typeof(EmptyDroneObservation).Assembly.Location, ".pdb"),
                typeof(NEngine.Admission.NativeFitting.EveOrdinaryQualification).Assembly.Location }
                .Select(p => new { Path = p, Bytes = new FileInfo(p).Length, Sha256 = Hash(p) }),
        }, Options)!;
    }

    private static string Hash(string path) => StaticDataFixture.Hash(File.ReadAllBytes(path));
    internal static void Save(string directory, string name, object? value)
        => File.WriteAllText(Path.Combine(directory, name), JsonSerializer.Serialize(value, Options));

    private sealed class BitsConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("bits", BitConverter.DoubleToInt64Bits(value).ToString("x16"));
            if (double.IsFinite(value)) writer.WriteNumber("value", value); else writer.WriteNull("value");
            writer.WriteEndObject();
        }
    }
}
