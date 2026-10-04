using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeHostReference;

public static class HostCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        var identity = Identity();
        foreach (var c in HostCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var actual = Observe(c, directory, out var control, capture: true);
            Write(directory, "actual.json", actual);
            Write(directory, "control.json", control);
            Console.WriteLine(c.Id + ": T113=" + control["T113Admitted"]
                + " T114=" + control["T114Admitted"] + " failure=" + actual["AnalyzeFailure"]
                + " errors=" + actual["Analysis"]?["Errors"]);
        }
        Write(output, "receipt.json", new
        {
            Identity = identity, RawCore = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll"),
            LoadedCore = typeof(EveFitting).Assembly.Location,
            FixtureAssemblySha256 = Hash(typeof(HostCapture).Assembly.Location),
            Cases = HostCases.All.Select(c => c.Id),
        });
    }

    internal static JsonObject Observe(HostCase c, string directory, out JsonObject control, bool capture = false)
    {
        var changes = new JsonArray();
        var files = HostCases.Files(c, changes);
        var request = HostCases.Request(c);
        var data = files.Compile();
        var instance = data.Data is null ? null :
            EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
        control = JsonSerializer.SerializeToNode(new
        {
            Label = "ALTERED CONTROL", OriginalInput = HostCases.Original(), AlteredInput = request,
            OriginalInputSha256 = StaticDataFixture.Hash(HostCases.OriginalBytes()),
            OriginalManifestSha256 = StaticDataFixture.Hash(new StaticDataFixture().ManifestBytes),
            DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
            InputSha256 = StaticDataFixture.Hash(InstanceFixture.Bytes(request)),
            SubsetSha256 = files.Manifest["subsetSha256"]!.GetValue<string>(),
            SourceManifestSha256 = instance?.Plan?.SourceManifestSha256, Changes = changes,
            Files = files.Manifest["files"], T113Admitted = data.Data is not null,
            T114Admitted = instance?.Plan is not null, T113Failure = data.Error, T114Failure = instance?.Error,
        }, CalibrationCapture.Options)!.AsObject();
        if (capture)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), InstanceFixture.Bytes(request));
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            foreach (var pair in files.Content)
            {
                var target = Path.Combine(directory, "files", pair.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, pair.Value);
            }
        }
        JsonNode? sources = null;
        JsonObject result;
        if (instance?.Plan is not null)
        {
            var stores = capture ? Stores() : [];
            using var fixture = new EffectFixture(files, request);
            Assert.Equal(control["DerivedManifestSha256"]!.GetValue<string>(),
                StaticDataFixture.Hash(files.ManifestBytes));
            if (capture) CopyStore(Assert.Single(Stores().Except(stores, StringComparer.Ordinal)),
                Path.Combine(directory, "store"));
            result = Public(fixture.Store, request);
            sources = JsonSerializer.SerializeToNode(ChargeProjection.Sources(fixture,
                Wire.Parse<EveFitRequest>(request.ToJsonString())), CalibrationCapture.Options);
        }
        else if (c.Independent && data.Data is not null)
        {
            // Only the two request-structure controls may observe the old public entry independently.
            Assert.NotNull(instance); Assert.NotNull(instance.Error); Assert.Null(instance.Plan);
            var store = new InstanceFixture().Store(Path.Combine(directory, "store"));
            result = Public(store, request);
        }
        else result = new JsonObject { ["Analysis"] = null, ["AnalyzeFailure"] = null };
        result["PublicAnalyzeExecuted"] = instance?.Plan is not null || c.Independent && data.Data is not null;
        result["IndependentPublicObservation"] = c.Independent && instance?.Plan is null && data.Data is not null;
        result["T113Failure"] = JsonSerializer.SerializeToNode(data.Error, CalibrationCapture.Options);
        result["T114Failure"] = JsonSerializer.SerializeToNode(instance?.Error, CalibrationCapture.Options);
        result["PairSources"] = sources;
        return result;
    }

    private static JsonObject Public(SdeStore store, JsonObject request)
    {
        EveFitAnalysis? analysis = null;
        object? failure = null;
        try { analysis = new EveFitting(store, useAnalysisCache: false)
                .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString())); }
        catch (EngineException e) { failure = new { e.Code, e.Message, e.Details, e.Issues }; }
        // Complete public result, including every diagnostic, null and double as IEEE-754 bits.
        return JsonSerializer.SerializeToNode(new { Analysis = analysis, AnalyzeFailure = failure },
            CalibrationCapture.Options)!.AsObject();
    }

    internal static object Identity()
    {
        var raw = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll");
        Assert.Equal(Hash(raw), Hash(typeof(EveFitting).Assembly.Location));
        var original = new StaticDataFixture();
        foreach (var file in original.Manifest["files"]!.AsArray())
        {
            var bytes = original.Content[file!["path"]!.GetValue<string>()];
            Assert.Equal(file["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            Assert.Equal(file["gitBlob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
            Assert.Equal(file["bytes"]!.GetValue<int>(), bytes.Length);
        }
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "313-377,722-735",
            ["Data/EveModuleConfiguration.cs"] = "1-50",
            ["Dogma/EveHullInstallation.cs"] = "1-26",
            ["Data/EveWeaponBaseline.cs"] = "1-48",
            ["Data/Sde.cs"] = "263-299", ["Attributes.cs"] = "1-12",
        };
        return new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCoreSha256 = Hash(raw),
            LoadedCoreSha256 = Hash(typeof(EveFitting).Assembly.Location),
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
            OriginalFiles = original.Manifest["files"],
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = Hash(Path.Combine(StaticDataFixture.Root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
        };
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
