using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

internal sealed class WarpSourceFixture : IDisposable
{
    private sealed record Import(string Directory, string Archive, string Sha256);
    private static readonly ConcurrentDictionary<string, Lazy<Import>> Imports = new();
    private readonly List<Action> observations = [];
    private WarpSourceEvidence? evidence;
    private bool completed;
    private object? publicDiagnostics;
    private object? compileDiagnostics;
    private object? nativeDiagnostics;
    private object? absenceDiagnostics;
    internal string DirectoryPath { get; }
    internal StaticDataFixture Files { get; }
    internal byte[] Input { get; }
    internal EveStaticDataResult Admission { get; }
    internal EveFitInstanceResult? Instances { get; }
    internal AdmittedEveStaticData Data => Assert.IsType<AdmittedEveStaticData>(Admission.Data);
    internal EveFitInstancePlan Plan => Assert.IsType<EveFitInstancePlan>(Instances?.Plan);

    internal WarpSourceFixture(string label, StaticDataFixture files, JsonObject request)
    {
        Files = files; Input = InstanceFixture.Bytes(request);
        DirectoryPath = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime",
            label + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
        var original = new StaticDataFixture();
        Assert.Equal(31, original.Content.Count);
        Assert.Equal("7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646",
            StaticDataFixture.Hash(original.ManifestBytes));
        foreach (var entry in original.Manifest["files"]!.AsArray())
            Assert.Equal(entry!["sha256"]!.GetValue<string>(),
                StaticDataFixture.Hash(original.Content[entry["path"]!.GetValue<string>()]));
        if (original.Content.Any(p => !p.Value.AsSpan().SequenceEqual(files.Content[p.Key]))) files.Seal();
        Bytes("original-request.json", PropulsionFixture.OriginalRequest()); Bytes("derived-request.json", Input);
        Bytes("original-manifest.json", original.ManifestBytes); Bytes("derived-manifest.json", files.ManifestBytes);
        Save("source-files.json", original.Content.Select(p => new
        {
            path = p.Key, original = Share(p.Value), derived = Share(files.Content[p.Key])
        }).ToArray());
        Save("classification.json", new { label, source = StaticDataFixture.Commit,
            altered = original.Content.Keys.Where(p => !original.Content[p].AsSpan()
                .SequenceEqual(files.Content[p])).ToArray(),
            completeOccurrences = "Original and derived JSONL byte files retain every ordered occurrence." });
        try
        {
            Admission = files.Compile(); Save("data-admission.json", Admission);
            if (Admission.Data is { } data)
            {
                Instances = EveFitInstanceAdmission.Compile(Input, data);
                Save("instance-admission.json", Instances);
            }
        }
        catch { Dispose(); throw; }
    }

    internal static JsonObject Request(StaticDataFixture files, int type, bool active = true,
        bool online = true, bool overheated = false)
    {
        var request = JsonNode.Parse(PropulsionFixture.OriginalRequest())!.AsObject();
        request["items"] = new JsonArray(new JsonObject { ["id"] = "tackle", ["typeId"] = type,
            ["slotIndex"] = 0, ["chargeTypeId"] = null, ["online"] = online,
            ["active"] = active, ["overheated"] = overheated });
        foreach (var skill in new[] { 3435, 3426, 3449, 3413, 3402, 3418, 28164 })
            PropulsionFixture.Train(request, files, skill, 5);
        return request;
    }

    internal SdeStore Store()
    {
        var contentKey = WarpSourceStorage.SealedContentKey(Files);
        var imported = Imports.GetOrAdd(contentKey, _ => new Lazy<Import>(() => ImportStore(contentKey))).Value;
        Assert.Equal(imported.Sha256, SdeCompiler.FileHash(imported.Archive));
        Save("store-identity.json", new { contentKey, imported.Directory, imported.Archive, imported.Sha256 });
        return new(imported.Directory);
    }

    private Import ImportStore(string contentKey)
    {
        var shared = Path.Combine(WarpSourceStorage.Root, "stores", contentKey);
        var archive = Path.Combine(shared, "store-input.zip");
        var directory = Path.Combine(shared, "store");
        var sourcePath = Path.Combine(shared, "source-lock.json");
        var contentPath = Path.Combine(shared, "sealed-content.txt");
        if (File.Exists(sourcePath))
        {
            var prior = JsonSerializer.Deserialize<SdeSourceLock>(File.ReadAllBytes(sourcePath))!;
            Assert.Equal(contentKey, File.ReadAllText(contentPath));
            Assert.Equal(prior.Sha256, SdeCompiler.FileHash(archive));
            return new(directory, archive, prior.Sha256);
        }
        Directory.CreateDirectory(shared);
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var (path, bytes) in Files.Content)
        {
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            foreach (var line in StaticDataFixture.Lines(bytes))
            {
                var id = JsonNode.Parse(line)!["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var prior))
                    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(prior), JsonNode.Parse(line)));
                else rows.Add(id, line);
            }
        }
        using var packed = new MemoryStream();
        using (var zip = new ZipArchive(packed, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (table, rows) in tables)
            {
                var entry = zip.CreateEntry(table + ".jsonl");
                entry.LastWriteTime = new DateTimeOffset(2026, 9, 10, 11, 9, 4, TimeSpan.Zero);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                foreach (var line in rows.Values) writer.WriteLine(line);
            }
        WarpSourceBudget.Write(archive, packed.ToArray());
        using var read = ZipFile.OpenRead(archive);
        var source = new SdeSourceLock { Dataset = "eve-online-sde", BuildNumber = 3503375,
            ReleaseDate = "2026-09-10T11:09:04Z", Format = "jsonl-zip",
            SourceUrl = "https://example.invalid/t191-original-record-union",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length), Sha256Provenance = "Original31 or labelled variant." };
        // Frozen Import writes normalized rows plus index/names/coverage. Reserve their conservative
        // bound: escaped source strings <=6x UTF8, normalized rows <=1x, and fixed metadata <=1KiB/row.
        var importBound = checked(8 * source.ExpandedBytes + 1024L * tables.Sum(t => t.Value.Count) + 131072);
        WarpSourceBudget.Reserve(importBound);
        SdeCompiler.Import(archive, source, directory);
        var importedBytes = new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories)
            .Sum(f => f.Length);
        WarpSourceBudget.Write(contentPath, Encoding.UTF8.GetBytes(contentKey));
        WarpSourceBudget.Write(sourcePath, JsonSerializer.SerializeToUtf8Bytes(source));
        WarpSourceBudget.RetainWrittenImport(importBound, importedBytes);
        return new(directory, archive, source.Sha256);
    }

    internal void Save(string name, object? value)
    {
        if (name == "absence-contract.json") absenceDiagnostics = value;
        if (name == "public-analysis.json" && value is EveFitAnalysis analysis)
            publicDiagnostics = new
                { analysis.StaticCoverageComplete, analysis.Coverage, analysis.Errors, analysis.Warnings };
        if (name == "public-compile-exception.json") compileDiagnostics = value;
        if (name == "native-application.json" && value is EveOrdinaryEffectResult native)
            nativeDiagnostics = new { hasPlan = native.Plan is not null, native.Error, native.Coverage,
                native.StateDiagnostics, native.SkillDiagnostics };
        if ((name.StartsWith("native-", StringComparison.Ordinal)
            || name is "data-admission.json" or "instance-admission.json") && Admission?.Data is { } data)
        {
            evidence ??= new(data, Path.GetFileName(DirectoryPath), Bytes, Share);
            evidence.Validate(value);
            observations.Add(() => Persist(name, evidence.Serialize(value)));
        }
        else observations.Add(() => Persist(name, PropulsionReference.Serialize(value)));
    }
    internal void Bytes(string name, byte[] value) => observations.Add(() => Persist(name, value));
    private WarpSourceSharedFile Share(byte[] value)
    {
        var identity = WarpSourceStorage.Identity(value);
        observations.Add(() => WarpSourceStorage.Persist(identity, value));
        return identity;
    }
    internal void Complete() => completed = true;
    public void Dispose()
    {
        if (!completed || Environment.GetEnvironmentVariable("NENGINE_CAPTURE_SUCCESS") == "1")
            foreach (var save in observations) save();
        else
        {
            Persist("derived-request.json", Input);
            var summary = new
            {
                caseId = Path.GetFileName(DirectoryPath), content = evidence?.ContentIdentity,
                sealedContentKey = WarpSourceStorage.SealedContentKey(Files),
                publicDiagnostics, compileDiagnostics, nativeDiagnostics, absenceDiagnostics
            };
            Persist("recording-summary.json", evidence?.SerializeSummary(summary)
                ?? PropulsionReference.Serialize(summary));
        }
        observations.Clear();
    }
    private void Persist(string name, byte[] bytes)
    {
        var path = Path.Combine(DirectoryPath, name);
        WarpSourceBudget.Write(path, bytes);
    }
}
