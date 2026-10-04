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

namespace NEngine.Integration.Tests.NativeFitting.SkillReference;

public static class SkillCapture
{
    internal static JsonSerializerOptions Options => CalibrationCapture.Options;
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output), "Capture refuses to overwrite any previous round.");
        Directory.CreateDirectory(output);
        Write(output, "identity.json", Identity());
        File.WriteAllBytes(Path.Combine(output, "original-input.json"), SkillCases.OriginalBytes);
        var original = new StaticDataFixture();
        File.WriteAllBytes(Path.Combine(output, "original-manifest.json"), original.ManifestBytes);
        foreach (var entry in original.Content)
        {
            var target = Path.Combine(output, "original-files", entry.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, entry.Value);
        }
        foreach (var id in SkillCases.All)
        {
            var directory = Path.Combine(output, id);
            Directory.CreateDirectory(directory);
            var request = SkillCases.Request(id);
            File.WriteAllBytes(Path.Combine(directory, "input.json"), InstanceFixture.Bytes(request));
            var files = new StaticDataFixture();
            var admitted = files.Compile();
            var instance = admitted.Data is null ? null :
                EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), admitted.Data);
            Write(directory, "control.json", ChargeCapture.Control(new(id), files, request, [],
                admitted.Error, instance?.Error, instance?.Plan));
            Write(directory, "admission.json", new
            { T113Succeeded = admitted.Succeeded, T113Failure = admitted.Error,
                T114Succeeded = instance?.Succeeded, T114Failure = instance?.Error,
                PlanPresent = instance?.Plan is not null });
            if (instance?.Plan is not { } plan)
            {
                Write(directory, "actual.json", new { PublicAnalyzeExecuted = false, Analysis = (object?)null,
                    AnalyzeFailure = (object?)null, PublicCompileExecuted = false, Compile = (object?)null });
                continue;
            }
            Write(directory, "sources.json", SkillSources.Project(plan));
            Write(directory, "sources-full.json", plan);
            var stores = Stores();
            using var fixture = new EffectFixture(files, request);
            CopyStore(Assert.Single(Stores().Except(stores, StringComparer.Ordinal)),
                Path.Combine(directory, "store"));
            File.WriteAllBytes(Path.Combine(directory, "store-manifest.json"), files.ManifestBytes);
            // EffectFixture reseals independent provenance copies; every original JSONL remains byte-identical.
            foreach (var entry in original.Content.Where(p => p.Key.EndsWith(".jsonl", StringComparison.Ordinal)))
                Assert.Equal(entry.Value, files.Content[entry.Key]);
            var actual = Observe(fixture, request);
            Write(directory, "actual.json", actual);
            Write(directory, "compile.json", Compile(fixture, request));
            Console.WriteLine(id + ": diagnostics=" + plan.Diagnostics.Count + " errors="
                + actual["Analysis"]?["Errors"]?.ToJsonString());
        }
        Write(output, "receipt.json", new { Identity = Identity(), OriginalsUnchanged = true, Cases = SkillCases.All });
    }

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
        return JsonSerializer.SerializeToNode(new { Analysis = analysis, AnalyzeFailure = failure }, Options)!
            .AsObject();
    }

    internal static JsonNode Compile(EffectFixture fixture, JsonObject request)
        => ChargeCapture.Compile(fixture, request);

    internal static object Identity()
    {
        var root = StaticDataFixture.Root;
        var raw = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll");
        var loaded = typeof(EveFitting).Assembly.Location;
        Assert.Equal(Hash(raw), Hash(loaded));
        var original = new StaticDataFixture();
        foreach (var entry in original.Manifest["files"]!.AsArray())
        {
            var path = entry!["path"]!.GetValue<string>();
            var bytes = original.Content[path];
            Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            Assert.Equal(entry["gitBlob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
            Assert.Equal(entry["bytes"]!.GetValue<int>(), bytes.Length);
        }
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "172-178,236-257,313-319,430-455,1033-1055",
            ["Dogma/EveRequiredSkills.cs"] = "1-17", ["Dogma/EveSourceTemplates.cs"] = "1-16",
            ["Fitting/Contracts.cs"] = "63-72", ["Attributes.cs"] = "1-9",
        };
        return new
        {
            FrozenCommit = StaticDataFixture.Commit, RawCoreSha256 = Hash(raw), LoadedCoreSha256 = Hash(loaded),
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
            OriginalInputSha256 = StaticDataFixture.Hash(SkillCases.OriginalBytes),
            SubsetSha256 = original.Manifest["subsetSha256"]!.GetValue<string>(),
            Files = original.Manifest["files"],
            Sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
                Sha256 = Hash(Path.Combine(root, "oracle/raw/src/src/NEngine.Core", p.Key)) }),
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
    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    private static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name), JsonSerializer.Serialize(value, Options));
}
