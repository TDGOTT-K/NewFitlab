using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeReference;

public static class ChargeCapture
{
    public static void Run(string output, string mode)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        var raw = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Hash(raw), Hash(loaded));
        var cases = mode == "initial" ? ChargeCases.All.Take(4).ToArray()
            : mode == "alternate" ? [ChargeCases.Alternate] : ChargeCases.All;
        foreach (var c in cases)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = ChargeCases.Files(c, changes);
            var request = ChargeCases.Request(c);
            files.Seal();
            var admission = files.Compile();
            var instance = admission.Data is null ? null :
                EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), admission.Data);
            File.WriteAllText(Path.Combine(directory, "input.json"), request.ToJsonString());
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            Write(directory, "control.json", Control(c, files, request, changes, admission.Error,
                instance?.Error, instance?.Plan));
            if (instance?.Plan is null)
            {
                Write(directory, "actual.json", new { Analysis = (object?)null, AnalyzeFailure = (object?)null,
                    T113Failure = admission.Error, T114Failure = instance?.Error, PublicAnalyzeExecuted = false });
                Console.WriteLine(c.Id + ": admission rejected");
                continue;
            }
            var stores = Stores();
            using var fixture = new EffectFixture(files, request);
            CopyStore(Assert.Single(Stores().Except(stores, StringComparer.Ordinal)),
                Path.Combine(directory, "store"));
            var actual = Observe(fixture, request, out var full);
            Write(directory, "actual.json", actual);
            File.WriteAllText(Path.Combine(directory, "full-analysis.json"), full);
            Console.WriteLine(c.Id + ": " + actual["AnalyzeFailure"]?.ToJsonString()
                + " errors=" + actual["Analysis"]?["Errors"]?.ToJsonString());
        }
        if (mode == "all")
            foreach (var id in new[] { "rifter-original", "rifter-cross" })
            {
                var c = ChargeCases.All.Single(c => c.Id == id);
                var request = ChargeCases.Request(c);
                using var fixture = new EffectFixture(ChargeCases.Files(c, []), request);
                Write(output, id + "-compile.json", Compile(fixture, request));
            }
        var original = new StaticDataFixture();
        foreach (var file in original.Manifest["files"]!.AsArray())
            Assert.Equal(file!["sha256"]!.GetValue<string>(),
                Hash(Path.Combine(StaticDataFixture.DirectoryPath, "files", file["path"]!.GetValue<string>())));
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "172-178,236-264,313-377",
            ["Data/EveWeaponBaseline.cs"] = "13-48",
            ["Data/Sde.cs"] = "263-299",
            ["Attributes.cs"] = "1-9",
        };
        Write(output, "receipt.json", new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCore = raw, RawCoreSha256 = Hash(raw),
            LoadedCore = loaded, LoadedCoreSha256 = Hash(loaded),
            FixtureAssemblySha256 = Hash(typeof(ChargeCapture).Assembly.Location),
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes), OriginalsUnchanged = true,
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = Hash(Path.Combine(StaticDataFixture.Root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
            Cases = cases.Select(c => c.Id).ToArray(),
        });
    }

    internal static object Control(ChargeCase c, StaticDataFixture files, JsonObject request,
        JsonArray changes, object? dataError, object? instanceError, EveFitInstancePlan? plan) => new
    {
        Label = c.Id.EndsWith("original", StringComparison.Ordinal) ? "ORIGINAL" : "ALTERED CONTROL",
        OriginalManifestSha256 = StaticDataFixture.Hash(new StaticDataFixture().ManifestBytes),
        DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes), Changes = changes,
        OriginalInput = ChargeCases.Original(c), AlteredInput = request,
        OriginalInputSha256 = StaticDataFixture.Hash(ChargeCases.OriginalBytes(c)),
        Files = files.Manifest["files"], T113Admitted = dataError is null, T114Admitted = plan is not null,
        T113Failure = dataError, T114Failure = instanceError,
        InputSha256 = StaticDataFixture.Hash(InstanceFixture.Bytes(request)),
        SubsetSha256 = files.Manifest["subsetSha256"]!.GetValue<string>(),
        SourceManifestSha256 = plan?.SourceManifestSha256,
    };

    internal static JsonObject Observe(EffectFixture fixture, JsonObject request, out string full)
    {
        var parsed = Wire.Parse<EveFitRequest>(request.ToJsonString());
        EveFitAnalysis? analysis = null;
        object? failure = null;
        try { analysis = new EveFitting(fixture.Store, useAnalysisCache: false).Analyze(parsed); }
        catch (EngineException e) { failure = new { e.Code, e.Message, e.Details, e.Issues }; }
        full = JsonSerializer.Serialize(new { Analysis = analysis, AnalyzeFailure = failure },
            CalibrationCapture.Options);
        return JsonSerializer.SerializeToNode(new
        {
            Analysis = analysis is null ? null : new
            { analysis.StaticCoverageComplete, analysis.Resources, analysis.Errors, analysis.Warnings },
            PairSources = ChargeProjection.Sources(fixture, parsed), AnalyzeFailure = failure,
        }, CalibrationCapture.Options)!.AsObject();
    }

    internal static JsonNode Compile(EffectFixture fixture, JsonObject request)
    {
        object result;
        try
        {
            var fit = new EveFitting(fixture.Store, useAnalysisCache: false)
                .Compile(Wire.Parse<EveFitRequest>(request.ToJsonString()));
            result = new { Succeeded = true, SnapshotPresent = fit.ExportGraph() is not null,
                Failure = (object?)null };
        }
        catch (EngineException e)
        { result = new { Succeeded = false, SnapshotPresent = false,
            Failure = new { e.Code, e.Message, e.Details, e.Issues } }; }
        return JsonSerializer.SerializeToNode(result, CalibrationCapture.Options)!;
    }

    private static string[] Stores()
    {
        var path = Path.Combine(StaticDataFixture.Root, "artifacts/T115");
        return Directory.Exists(path) ? Directory.GetDirectories(path) : [];
    }
    private static void CopyStore(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: false);
        }
    }
    private static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name),
            JsonSerializer.Serialize(value, CalibrationCapture.Options));
    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
}
