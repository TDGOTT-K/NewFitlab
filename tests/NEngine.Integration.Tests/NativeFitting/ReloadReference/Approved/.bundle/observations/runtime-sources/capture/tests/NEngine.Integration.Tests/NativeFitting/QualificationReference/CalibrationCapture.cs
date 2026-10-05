using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.QualificationReference;

// Probe only writes to a new caller-specified .tools directory. Tests never regenerate frozen expectations.
public static class CalibrationCapture
{
    internal static JsonSerializerOptions Options => new()
    { WriteIndented = true, Converters = { new DoubleBitsConverter() } };

    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        var original = new StaticDataFixture();
        var root = StaticDataFixture.Root;
        var raw = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Hash(raw), Hash(loaded));
        foreach (var c in CalibrationCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = CalibrationCases.Files(c, changes);
            var request = CalibrationCases.Request(c);
            using var fixture = new EffectFixture(files, request);
            var result = Observe(fixture, request, out var full);
            File.WriteAllText(Path.Combine(directory, "input.json"), request.ToJsonString());
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            Write(directory, "control.json", new
            {
                Label = changes.Count == 0 ? "ORIGINAL DATA / INPUT CONTROL" : "ALTERED CONTROL",
                OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
                DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes), Changes = changes,
                Files = files.Manifest["files"], T113Admitted = true, T114Admitted = true,
                fixture.Plan.InputSha256, fixture.Plan.SubsetSha256, fixture.Plan.SourceManifestSha256,
            });
            Write(directory, "actual.json", result);
            File.WriteAllText(Path.Combine(directory, "full-analysis.json"), full);
            Console.WriteLine(c.Id + ": " + result.ToJsonString());
        }
        foreach (var file in original.Manifest["files"]!.AsArray())
        {
            var relative = file!["path"]!.GetValue<string>();
            Assert.Equal(file["sha256"]!.GetValue<string>(),
                Hash(Path.Combine(StaticDataFixture.DirectoryPath, "files", relative)));
        }
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "172-178, 241-258, 313-356, 814-865",
            ["Dogma/DogmaGraph.cs"] = "101-167",
            ["Fitting/Contracts.cs"] = "63-71",
        };
        Write(output, "receipt.json", new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCore = raw, RawCoreSha256 = Hash(raw),
            LoadedCore = loaded, LoadedCoreSha256 = Hash(loaded),
            FixtureAssembly = typeof(CalibrationCapture).Assembly.Location,
            FixtureAssemblySha256 = Hash(typeof(CalibrationCapture).Assembly.Location),
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes), OriginalsUnchanged = true,
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = Hash(Path.Combine(root, "oracle/raw/src/src/NEngine.Core", p.Key)) }).ToArray(),
            Cases = CalibrationCases.All.Select(c => c.Id).ToArray(),
        });
    }

    internal static JsonObject Observe(EffectFixture fixture, JsonObject request, out string full)
    {
        var engine = new EveFitting(fixture.Store, useAnalysisCache: false);
        EveFitAnalysis? analysis = null;
        object? failure = null;
        try { analysis = engine.Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString())); }
        catch (EngineException e) { failure = new { e.Code, e.Message, e.Details }; }
        full = JsonSerializer.Serialize(new { Analysis = analysis, AnalyzeFailure = failure }, Options);
        var roots = fixture.Plan.Instances.Where(i => i.CategoryId == 7 &&
            fixture.Data.TypeDogma.Single(d => d.Record.Id == i.TypeId).Effects.Any(e => e.EffectId == 2663))
            .Select(i => i.Id + "/1153").ToArray();
        // Preserve computation source order. The frozen engine separately sorts explanatory dependencies.
        var values = analysis is null ? null : roots.Select(key => analysis.Attributes[key]).ToArray();
        object? projection = analysis is null ? null : new
        {
            analysis.StaticCoverageComplete, analysis.Errors, analysis.Warnings, analysis.Resources,
            CalibrationTraces = values,
            CalibrationUsed = analysis.MetricReadouts.Readings["resources.calibration.used"],
            CalibrationCapacity = analysis.MetricReadouts.Readings["resources.calibration.capacity"],
        };
        return JsonSerializer.SerializeToNode(new
        { RigReadOrder = roots, Analysis = projection, AnalyzeFailure = failure }, Options)!.AsObject();
    }

    private static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name), JsonSerializer.Serialize(value, Options));
    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    private sealed class DoubleBitsConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToInt64Bits(value).ToString("x16"));
    }
}
