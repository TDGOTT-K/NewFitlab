using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullReference;

public static class HullCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        Write(output, "identity.json", Identity());
        foreach (var c in HullCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = HullCases.Files(c, changes);
            var request = HullCases.Request(c);
            files.Seal();
            var data = files.Compile();
            var instance = data.Data is null ? null :
                EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), InstanceFixture.Bytes(request));
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            foreach (var (path, bytes) in files.Content)
            {
                var destination = Path.Combine(directory, "files", path);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.WriteAllBytes(destination, bytes);
            }
            Write(directory, "control.json", Control(c, files, request, changes, data.Error,
                instance?.Error, instance?.Plan));
            if (instance?.Plan is null)
            {
                Write(directory, "actual.json", new { Analysis = (object?)null, AnalyzeFailure = (object?)null,
                    T113Failure = data.Error, T114Failure = instance?.Error, PublicAnalyzeExecuted = false });
                Console.WriteLine(c.Id + ": admission rejected");
                continue;
            }
            var stores = Stores();
            using var fixture = new EffectFixture(files, request);
            CopyStore(Assert.Single(Stores().Except(stores, StringComparer.Ordinal)),
                Path.Combine(directory, "store"));
            Write(directory, "sources.json", HullSources.Read(fixture));
            var actual = Observe(fixture, request);
            Write(directory, "actual.json", actual);
            Console.WriteLine(c.Id + ": " + actual["AnalyzeFailure"]?.ToJsonString()
                + " errors=" + actual["Analysis"]?["Errors"]?.ToJsonString());
        }
        foreach (var id in new[] { "original", "group-mismatch" })
        {
            var c = HullCases.All.Single(c => c.Id == id);
            var request = HullCases.Request(c);
            using var fixture = new EffectFixture(HullCases.Files(c, []), request);
            Write(output, id + "-compile.json", ChargeCapture.Compile(fixture, request));
        }
        CheckOriginals();
    }

    internal static object Control(HullCase c, StaticDataFixture files, JsonObject request,
        JsonArray changes, object? dataError, object? instanceError, EveFitInstancePlan? plan) => new
    {
        Label = c.Id == "original" ? "ORIGINAL" : "ALTERED CONTROL",
        OriginalManifestSha256 = StaticDataFixture.Hash(new StaticDataFixture().ManifestBytes),
        DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes), Changes = changes,
        OriginalInput = JsonNode.Parse(HullCases.OriginalBytes()), AlteredInput = request,
        OriginalInputSha256 = StaticDataFixture.Hash(HullCases.OriginalBytes()),
        Files = files.Manifest["files"], T113Admitted = dataError is null, T114Admitted = plan is not null,
        T113Failure = dataError, T114Failure = instanceError,
        InputSha256 = StaticDataFixture.Hash(InstanceFixture.Bytes(request)),
        SubsetSha256 = files.Manifest["subsetSha256"]!.GetValue<string>(),
        SourceManifestSha256 = plan?.SourceManifestSha256,
    };

    internal static JsonObject Observe(EffectFixture fixture, JsonObject request)
    {
        EveFitAnalysis? analysis = null;
        object? failure = null;
        try
        {
            analysis = new EveFitting(fixture.Store, useAnalysisCache: false)
                .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        }
        catch (EngineException e) { failure = new { e.Code, e.Message, e.Details, e.Issues }; }
        return JsonSerializer.SerializeToNode(new { Analysis = analysis, AnalyzeFailure = failure,
            T113Failure = (object?)null, T114Failure = (object?)null, PublicAnalyzeExecuted = true },
            CalibrationCapture.Options)!.AsObject();
    }

    internal static object Identity()
    {
        var raw = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Hash(raw), Hash(loaded));
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveHullInstallation.cs"] = "1-27",
            ["Dogma/EveFitting.cs"] = "172-178,236-264,313-377,1033-1055",
            ["Fitting/Contracts.cs"] = "63-71",
        };
        return new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCoreSha256 = Hash(raw), LoadedCoreSha256 = Hash(loaded),
            OriginalManifestSha256 = StaticDataFixture.Hash(new StaticDataFixture().ManifestBytes),
            OriginalInputSha256 = StaticDataFixture.Hash(HullCases.OriginalBytes()),
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = Hash(Path.Combine(StaticDataFixture.Root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
        };
    }

    internal static void CheckOriginals()
    {
        var original = new StaticDataFixture();
        foreach (var file in original.Manifest["files"]!.AsArray())
        {
            var bytes = original.Content[file!["path"]!.GetValue<string>()];
            Assert.Equal(file["bytes"]!.GetValue<int>(), bytes.Length);
            Assert.Equal(file["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            Assert.Equal(file["gitBlob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
        }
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
