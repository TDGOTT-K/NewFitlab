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
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillHostReference;

public static class SkillHostCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output), "Capture refuses every existing round.");
        Directory.CreateDirectory(output);
        Write(output, "identity.json", Identity());
        var original = new StaticDataFixture();
        File.WriteAllBytes(Path.Combine(output, "original-input.json"), SkillCases.OriginalBytes);
        File.WriteAllBytes(Path.Combine(output, "original-manifest.json"), original.ManifestBytes);
        CopyFiles(original, Path.Combine(output, "original-files"));
        foreach (var c in SkillHostCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var actual = Observe(c, directory);
            Write(directory, "observed.json", actual);
            Console.WriteLine(c.Id + ": " + actual["Admission"]!.ToJsonString()
                + " AnalyzeFailure=" + actual["Actual"]!["AnalyzeFailure"]?.ToJsonString()
                + " Errors=" + actual["Actual"]!["Analysis"]?["Errors"]?.ToJsonString()
                + " Compile=" + actual["Compile"]?.ToJsonString());
        }
        Write(output, "receipt.json", new { Identity = Identity(), Cases = SkillHostCases.All,
            LoadedCore = typeof(EveFitting).Assembly.Location,
            FixtureAssemblySha256 = Hash(typeof(SkillHostCapture).Assembly.Location) });
    }

    internal static JsonObject Observe(SkillHostCase c, string? directory = null)
    {
        var changes = new JsonArray();
        var files = SkillHostCases.Files(c, changes);
        var request = SkillHostCases.Request(c);
        var data = files.Compile();
        var instance = data.Data is null ? null :
            EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
        var admission = Node(new { T113Succeeded = data.Succeeded, T113Failure = data.Error,
            T114Succeeded = instance?.Succeeded, T114Failure = instance?.Error,
            PlanPresent = instance?.Plan is not null });
        var control = Node(ChargeCapture.Control(new(c.Id), files, request, changes,
            data.Error, instance?.Error, instance?.Plan));
        if (directory is not null)
        {
            File.WriteAllBytes(Path.Combine(directory, "input.json"), InstanceFixture.Bytes(request));
            File.WriteAllBytes(Path.Combine(directory, "admission-manifest.json"), files.ManifestBytes);
            CopyFiles(files, Path.Combine(directory, "admission-files"));
        }
        JsonNode? sources = null;
        JsonNode? storeIdentity = null;
        JsonObject actual = new() { ["Analysis"] = null, ["AnalyzeFailure"] = null };
        JsonNode? compile = null;
        var executed = false;
        var independent = false;
        if (instance?.Plan is { } plan)
        {
            SkillSourceAssertions.Verify(plan, files, request);
            SkillHostSources.Verify(plan, files);
            sources = Node(SkillHostSources.Project(plan));
            if (directory is not null) Write(directory, "sources-full.json", plan);
            var stores = directory is null ? [] : Stores();
            var jsonl = files.Content.Where(p => p.Key.EndsWith(".jsonl", StringComparison.Ordinal))
                .ToDictionary(p => p.Key, p => StaticDataFixture.Hash(p.Value));
            using var fixture = new EffectFixture(files, request);
            foreach (var pair in jsonl) Assert.Equal(pair.Value, StaticDataFixture.Hash(files.Content[pair.Key]));
            storeIdentity = Node(new { ManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
                fixture.Plan.SubsetSha256, fixture.Plan.SourceManifestSha256, Files = files.Manifest["files"] });
            if (directory is not null)
            {
                CopyStore(Assert.Single(Stores().Except(stores, StringComparer.Ordinal)),
                    Path.Combine(directory, "store"));
                File.WriteAllBytes(Path.Combine(directory, "store-manifest.json"), files.ManifestBytes);
            }
            actual = SkillCapture.Observe(fixture, request);
            compile = SkillCapture.Compile(fixture, request);
            actual["PairSources"] = Node(ChargeProjection.Sources(fixture,
                Wire.Parse<EveFitRequest>(request.ToJsonString())));
            executed = true;
        }
        else if (c.Independent && data.Data is not null)
        {
            Assert.NotNull(instance); Assert.NotNull(instance.Error); Assert.Null(instance.Plan);
            var storePath = directory is null ? Path.Combine(StaticDataFixture.Root,
                ".tools/T149-independent", Guid.NewGuid().ToString("N")) : Path.Combine(directory, "store");
            var store = new InstanceFixture().Store(storePath);
            actual = Public(store, request);
            compile = Compile(store, request);
            if (directory is null) Directory.Delete(storePath, recursive: true);
            executed = true; independent = true;
        }
        if (!actual.ContainsKey("PairSources")) actual["PairSources"] = null;
        actual["PublicAnalyzeExecuted"] = executed;
        actual["IndependentPublicObservation"] = independent;
        return Node(new { Admission = admission, Control = control, Sources = sources,
            StoreIdentity = storeIdentity, Actual = actual, PublicCompileExecuted = executed,
            Compile = compile }).AsObject();
    }

    private static JsonObject Public(SdeStore store, JsonObject request)
    {
        EveFitAnalysis? analysis = null;
        object? failure = null;
        try { analysis = new EveFitting(store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString())); }
        catch (EngineException e) { failure = new { e.Code, e.Message, e.Details, e.Issues }; }
        return Node(new { Analysis = analysis, AnalyzeFailure = failure }).AsObject();
    }

    private static JsonNode Compile(SdeStore store, JsonObject request)
    {
        object result;
        try
        {
            var fit = new EveFitting(store, useAnalysisCache: false)
                .Compile(Wire.Parse<EveFitRequest>(request.ToJsonString()));
            result = new { Succeeded = true, SnapshotPresent = fit.ExportGraph() is not null,
                Failure = (object?)null };
        }
        catch (EngineException e)
        { result = new { Succeeded = false, SnapshotPresent = false,
            Failure = new { e.Code, e.Message, e.Details, e.Issues } }; }
        return Node(result);
    }

    internal static object Identity()
    {
        var root = StaticDataFixture.Root;
        var raw = Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll");
        Assert.Equal(Hash(raw), Hash(typeof(EveFitting).Assembly.Location));
        var files = new StaticDataFixture();
        SkillHostSources.VerifyFiles(files);
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveFitting.cs"] = "172-178,236-257,313-377,430-455,654-661,722-735,1033-1055",
            ["Dogma/EveRequiredSkills.cs"] = "1-17", ["Dogma/EveSourceTemplates.cs"] = "1-16",
            ["Fitting/Contracts.cs"] = "63-72", ["Attributes.cs"] = "1-12",
            ["Data/EveModuleConfiguration.cs"] = "1-50", ["Dogma/EveHullInstallation.cs"] = "1-26",
            ["Data/EveWeaponBaseline.cs"] = "1-48", ["Data/Sde.cs"] = "263-299",
            ["Dogma/DogmaDeclarativeModifiers.cs"] = "1-16",
        };
        var sources = windows.Select(p => new { Path = p.Key, Window = p.Value,
            Sha256 = Hash(Path.Combine(root, "oracle/raw/src/src/NEngine.Core", p.Key)) }).ToArray();
        Assert.Equal("5eafda52e033dfd6801c7ea83e5e5be715be296ead14f68530b1e23291ddd13b",
            sources.Single(s => s.Path == "Dogma/DogmaDeclarativeModifiers.cs").Sha256);
        return new { FrozenCommit = StaticDataFixture.Commit, RawCoreSha256 = Hash(raw),
            LoadedCoreSha256 = Hash(typeof(EveFitting).Assembly.Location),
            OriginalInputSha256 = StaticDataFixture.Hash(SkillCases.OriginalBytes),
            OriginalManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
            SubsetSha256 = files.Manifest["subsetSha256"], SourceManifestSha256 = StaticDataFixture.SourceHash,
            Files = files.Manifest["files"], Sources = sources };
    }

    internal static JsonNode Node(object value) => JsonSerializer.SerializeToNode(value, SkillCapture.Options)!;
    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    private static void Write(string directory, string name, object value)
        => File.WriteAllText(Path.Combine(directory, name), JsonSerializer.Serialize(value, SkillCapture.Options));
    private static void CopyFiles(StaticDataFixture files, string directory)
    {
        foreach (var pair in files.Content)
        {
            var path = Path.Combine(directory, pair.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, pair.Value);
        }
    }
    private static string[] Stores()
    {
        var path = Path.Combine(StaticDataFixture.Root, "artifacts/T115");
        return Directory.Exists(path) ? Directory.GetDirectories(path) : [];
    }
    private static void CopyStore(string source, string target)
    {
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var path = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path, overwrite: false);
        }
    }
}
