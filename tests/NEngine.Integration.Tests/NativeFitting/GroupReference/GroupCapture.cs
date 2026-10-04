using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.GroupReference;

public static class GroupCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output));
        Directory.CreateDirectory(output);
        var raw = Path.Combine(StaticDataFixture.Root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Hash(raw), Hash(loaded));
        foreach (var c in GroupCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var changes = new JsonArray();
            var files = GroupCases.Files(c, changes);
            var request = GroupCases.Request(c);
            var stores = Stores();
            using var fixture = new EffectFixture(files, request);
            var store = Assert.Single(Stores().Except(stores, StringComparer.Ordinal));
            CopyStore(store, Path.Combine(directory, "store"));
            var result = Observe(fixture, request, out var full);
            File.WriteAllText(Path.Combine(directory, "input.json"), request.ToJsonString());
            File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
            Write(directory, "control.json", new
            {
                Label = c.Id.EndsWith("original", StringComparison.Ordinal) ? "ORIGINAL" : "ALTERED CONTROL",
                OriginalManifestSha256 = StaticDataFixture.Hash(new StaticDataFixture().ManifestBytes),
                DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes), Changes = changes,
                OriginalInput = GroupCases.Original(c), AlteredInput = request,
                OriginalInputSha256 = StaticDataFixture.Hash(
                    System.Text.Encoding.UTF8.GetBytes(GroupCases.Original(c).ToJsonString())),
                Files = files.Manifest["files"], T113Admitted = true, T114Admitted = true,
                fixture.Plan.InputSha256, fixture.Plan.SubsetSha256, fixture.Plan.SourceManifestSha256,
            });
            Write(directory, "actual.json", result);
            File.WriteAllText(Path.Combine(directory, "full-analysis.json"), full);
            Console.WriteLine(c.Id + ": " + result["Analysis"]?["Errors"]?.ToJsonString());
        }
        foreach (var id in new[] { "group-exact", "group-exceeded" })
        {
            var c = GroupCases.All.Single(c => c.Id == id);
            var request = GroupCases.Request(c);
            using var fixture = new EffectFixture(GroupCases.Files(c, []), request);
            Write(output, id + "-compile.json", Compile(fixture, request));
        }
        var original = new StaticDataFixture();
        foreach (var file in original.Manifest["files"]!.AsArray())
            Assert.Equal(file!["sha256"]!.GetValue<string>(),
                Hash(Path.Combine(StaticDataFixture.DirectoryPath, "files", file["path"]!.GetValue<string>())));
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "172-178,236-258,313-356,719-735,814-865,1020-1033",
            ["Dogma/DogmaGraph.cs"] = "101-167,202",
            ["Fitting/Contracts.cs"] = "63-71",
        };
        Write(output, "receipt.json", new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCore = raw, RawCoreSha256 = Hash(raw),
            LoadedCore = loaded, LoadedCoreSha256 = Hash(loaded),
            FixtureAssemblySha256 = Hash(typeof(GroupCapture).Assembly.Location),
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes), OriginalsUnchanged = true,
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = Hash(Path.Combine(StaticDataFixture.Root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
            Cases = GroupCases.All.Select(c => c.Id).ToArray(),
        });
    }

    internal static JsonObject Observe(EffectFixture fixture, JsonObject request, out string full)
    {
        var engine = new EveFitting(fixture.Store, useAnalysisCache: false);
        EveFitAnalysis? analysis = null;
        object? failure = null;
        try { analysis = engine.Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString())); }
        catch (EngineException e) { failure = new { e.Code, e.Message, e.Details }; }
        full = JsonSerializer.Serialize(new { Analysis = analysis, AnalyzeFailure = failure },
            CalibrationCapture.Options);
        return JsonSerializer.SerializeToNode(new
        {
            Analysis = analysis is null ? null : new
            { analysis.StaticCoverageComplete, analysis.Resources, analysis.Errors, analysis.Warnings },
            Sources = analysis is null ? null : GroupProjection.Sources(fixture,
                Wire.Parse<EveFitRequest>(request.ToJsonString()), analysis),
            AnalyzeFailure = failure,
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
        { result = new { Succeeded = false, SnapshotPresent = false, Failure = new { e.Code, e.Message, e.Details } }; }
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
