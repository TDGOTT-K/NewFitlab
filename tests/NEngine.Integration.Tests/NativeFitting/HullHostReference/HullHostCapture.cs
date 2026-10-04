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
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.SkillHostReference;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullHostReference;

public static class HullHostCapture
{
    public static void Run(string output)
    {
        Assert.False(Directory.Exists(output), "Capture refuses every existing round.");
        Directory.CreateDirectory(output);
        Write(output, "identity.json", Identity());
        var original = new StaticDataFixture();
        File.WriteAllBytes(Path.Combine(output, "original-input.json"), HullCases.OriginalBytes());
        File.WriteAllBytes(Path.Combine(output, "original-manifest.json"), original.ManifestBytes);
        CopyFiles(original, Path.Combine(output, "original-files"));
        foreach (var c in HullHostCases.All)
        {
            var directory = Path.Combine(output, c.Id);
            Directory.CreateDirectory(directory);
            var actual = Observe(c, directory);
            Write(directory, "observed.json", actual);
            Console.WriteLine(c.Id + ": " + actual["Admission"]!.ToJsonString()
                + " Failure=" + actual["Actual"]!["AnalyzeFailure"]?.ToJsonString()
                + " Errors=" + actual["Actual"]!["Analysis"]?["Errors"]?.ToJsonString());
        }
        Write(output, "receipt.json", new { Identity = Identity(), Cases = HullHostCases.All,
            LoadedCore = typeof(EveFitting).Assembly.Location,
            FixtureAssemblySha256 = Hash(typeof(HullHostCapture).Assembly.Location) });
    }

    internal static JsonObject Observe(HullHostCase c, string? directory = null)
    {
        var changes = new JsonArray();
        var files = HullHostCases.Files(c, changes);
        var request = HullHostCases.Request(c);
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
        JsonNode? carrier = null;
        JsonObject actual = new() { ["Analysis"] = null, ["AnalyzeFailure"] = null };
        var executed = false;
        var independent = false;
        if (instance?.Plan is { } plan)
        {
            HullHostSources.Verify(plan, files, request);
            if (directory is not null) Write(directory, "sources-full.json", plan);
            var stores = directory is null ? [] : Stores();
            using var fixture = new EffectFixture(files, request);
            Assert.Equal(control["DerivedManifestSha256"]!.GetValue<string>(),
                StaticDataFixture.Hash(files.ManifestBytes));
            sources = Node(HullHostSources.Project(fixture));
            storeIdentity = StoreIdentity(fixture);
            PreserveStore(directory, files, stores);
            actual = Public(fixture.Store, request);
            actual["PairSources"] = Node(ChargeProjection.Sources(fixture,
                Wire.Parse<EveFitRequest>(request.ToJsonString())));
            executed = true;
        }
        else if (c.Independent && data.Data is not null)
        {
            Assert.NotNull(instance); Assert.NotNull(instance.Error); Assert.Null(instance.Plan);
            var carrierRequest = HullHostCases.Original();
            var carrierResult = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(carrierRequest), data.Data);
            Assert.True(carrierResult.Succeeded);
            HullHostSources.Verify(carrierResult.Plan!, files, carrierRequest);
            var stores = directory is null ? [] : Stores();
            using var fixture = new EffectFixture(files, carrierRequest);
            Assert.Equal(control["DerivedManifestSha256"]!.GetValue<string>(),
                StaticDataFixture.Hash(files.ManifestBytes));
            storeIdentity = StoreIdentity(fixture);
            carrier = Node(new { Input = carrierRequest,
                InputSha256 = StaticDataFixture.Hash(InstanceFixture.Bytes(carrierRequest)),
                Admission = new { T113Succeeded = data.Succeeded, T113Failure = data.Error,
                    T114Succeeded = carrierResult.Succeeded, T114Failure = carrierResult.Error,
                    PlanPresent = carrierResult.Plan is not null },
                Identity = new { fixture.Plan.InputSha256, fixture.Plan.Binding,
                    fixture.Plan.SubsetSha256, fixture.Plan.SourceManifestSha256 },
                StoreIdentity = storeIdentity, PublicAnalyzeExecuted = false });
            Assert.Equal(BitConverter.DoubleToInt64Bits(c.Group),
                BitConverter.DoubleToInt64Bits(fixture.Store.ExplicitAttributes(520)[1298]));
            if (directory is not null)
                File.WriteAllBytes(Path.Combine(directory, "store-carrier-input.json"),
                    InstanceFixture.Bytes(carrierRequest));
            PreserveStore(directory, files, stores);
            actual = Public(fixture.Store, request);
            executed = true; independent = true;
        }
        if (!actual.ContainsKey("PairSources")) actual["PairSources"] = null;
        actual["PublicAnalyzeExecuted"] = executed;
        actual["IndependentPublicObservation"] = independent;
        return Node(new { Admission = admission, Control = control, Sources = sources,
            StoreIdentity = storeIdentity, StoreCarrier = carrier, Actual = actual }).AsObject();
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

    internal static JsonNode Identity()
    {
        var identity = Node(SkillHostCapture.Identity()).AsObject();
        var windows = new Dictionary<string, string>
        {
            ["Dogma/EveHullInstallation.cs"] = "1-27",
            ["Dogma/EveFitting.cs"] = "172-178,313-377,430-455,722-735,1033-1055",
            ["Fitting/Contracts.cs"] = "63-72", ["Attributes.cs"] = "1-12",
        };
        identity["Sources"] = Node(windows.Select(p => new { Path = p.Key, Window = p.Value,
            Sha256 = Hash(Path.Combine(StaticDataFixture.Root, "oracle/raw/src/src/NEngine.Core", p.Key)) }));
        return identity;
    }

    private static JsonNode StoreIdentity(EffectFixture fixture) => Node(new
    {
        ManifestSha256 = StaticDataFixture.Hash(fixture.Files.ManifestBytes),
        fixture.Plan.SubsetSha256, fixture.Plan.SourceManifestSha256, Files = fixture.Files.Manifest["files"],
    });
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
    private static void PreserveStore(string? directory, StaticDataFixture files, string[] before)
    {
        if (directory is null) return;
        var source = Assert.Single(Stores().Except(before, StringComparer.Ordinal));
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var path = Path.Combine(directory, "store", Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path, overwrite: false);
        }
        File.WriteAllBytes(Path.Combine(directory, "store-manifest.json"), files.ManifestBytes);
        var store = Path.Combine(directory, "store");
        Write(directory, "store-files.json", Directory.GetFiles(store, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal).Select(file => new
            { Path = Path.GetRelativePath(store, file).Replace('\\', '/'),
                Bytes = new FileInfo(file).Length, Sha256 = Hash(file) }));
    }
}
