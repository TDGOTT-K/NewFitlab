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
    private sealed record Import(string Directory, string Archive, string Sha256, bool Readonly = false);
    private static readonly ConcurrentDictionary<string, Lazy<Import>> Imports = new();
    private readonly List<Action> observations = [];
    private WarpSourceEvidence? evidence;
    private bool completed;
    private object? publicDiagnostics;
    private object? compileDiagnostics;
    private object? nativeDiagnostics;
    private object? absenceDiagnostics;
    private object? storeDiagnostics;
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
        Save("store-identity.json", new { contentKey, imported.Directory, imported.Archive, imported.Sha256,
            readonlyReuse = imported.Readonly, newStoreWriteBytes = imported.Readonly ? 0L : (long?)null });
        return new(imported.Directory);
    }

    private Import ImportStore(string contentKey)
    {
        var shared = Path.Combine(WarpSourceStorage.Root, "stores", contentKey);
        var archive = Path.Combine(shared, "store-input.zip");
        var directory = Path.Combine(shared, "store");
        var sourcePath = Path.Combine(shared, "source-lock.json");
        var contentPath = Path.Combine(shared, "sealed-content.txt");
        var readonlyRoot = Environment.GetEnvironmentVariable("T191_READONLY_STORE_ROOT");
        if (string.IsNullOrEmpty(readonlyRoot) && File.Exists(sourcePath))
        {
            var prior = JsonSerializer.Deserialize<SdeSourceLock>(File.ReadAllBytes(sourcePath))!;
            Assert.Equal(contentKey, File.ReadAllText(contentPath));
            Assert.Equal(prior.Sha256, SdeCompiler.FileHash(archive));
            return new(directory, archive, prior.Sha256);
        }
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
        var archiveBytes = packed.ToArray();
        using var read = new ZipArchive(new MemoryStream(archiveBytes), ZipArchiveMode.Read);
        var source = new SdeSourceLock { Dataset = "eve-online-sde", BuildNumber = 3503375,
            ReleaseDate = "2026-09-10T11:09:04Z", Format = "jsonl-zip",
            SourceUrl = "https://example.invalid/t191-original-record-union",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = archiveBytes.Length,
            Sha256 = StaticDataFixture.Hash(archiveBytes), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length), Sha256Provenance = "Original31 or labelled variant." };
        if (!string.IsNullOrEmpty(readonlyRoot)) return ReadonlyImport(readonlyRoot, contentKey, source);
        WarpSourceBudget.Write(archive, archiveBytes);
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

    private static Import ReadonlyImport(string root, string contentKey, SdeSourceLock source)
    {
        var (caseName, manifestHash) = contentKey switch
        {
            "14cb8c08681b3630caa963a0306028a1cedd7c8bf5f909601a4289655a1cecd6" =>
                ("metadata-group-7c4ffce6b38349c9ad174392a1616447",
                 "6f673fd44b9e733153183124a35461180ae7f220a19d93077ca88dcd141aa212"),
            "2a25a061f091731cb4dc4db86a076203f0b97aa0ed81fab92d9a023d18320655" =>
                ("metadata-direct-skill-931c3f2828d94df5b158dfbbdae30540",
                 "50c209bbf838f3f410f58d0c876319f528b7b013a0c5dab5520c8492646e22b1"),
            "e31b4e90eefb8af7f76bba86d60922dbca10969b7243e195ca049e7c14e4a7d6" =>
                ("stop-6441-name-a3f810b0487e40ff968c14861dce6717",
                 "f53a8e1816657b241494380662527e0d3f8d87c1eef13fd04ba9719066536ec6"),
            "dd049c29372ab312c3b1f7dcae4f5543dacb888647989a800e7f1d15a8ee92d2" =>
                ("stop-6441-effectCategoryID-e0c5f3c0e4d544268dae693ed8bb9fa1",
                 "0d94ec45addb4e0c6b9c93f9b1e45e1b77cf113b12b98d52046a71925201e6da"),
            "f98a199bdbba52bd4a397e3a6417e96ef02d5481c463f9ff193da184fbb3f55e" =>
                ("stop-6441-durationAttributeID-0dd01779407a47909c15e82f13c96ea0",
                 "ae467e202aa40dca3bf850ce8635668c9b2067dbbebabaac21d2ea615920dd8b"),
            "6caec3b386e8f8378d50eb5a12ff07fdd9b7f0e35e9147dbe65820bdc6f97945" =>
                ("stop-6441-rangeAttributeID-19c46d2bff41479ca11a4a08de4bae32",
                 "49d2fd5eef1f8e2807461855676e6f94a25d3b6b39ea969206a51b327775b390"),
            "b2dba700c9227d05cad00532217e8bb0bd8030038a52d82ba909af5c72c3c138" =>
                ("stop-6442-name-3a1148fe02524351a247806d353042ca",
                 "c61a4028af23c997ccc063291c429b5e4d6baec4f9eb1fd55729191e1b4ecb48"),
            "3197ccad0a82e6c3c1bf42da29e1cc1dd9816825d9d11275af65fec5d324f702" =>
                ("stop-6442-effectCategoryID-f3d7ff8789924209bb7944a7cbe7683f",
                 "bcea60b09747d6082a83641712a13f18037ee271125965619ce17e97041ad2eb"),
            "8a618c410dddf45425a5d3d296e068d47a8a2ef0c1d216c96c11a6e03ba1dfd2" =>
                ("stop-6442-durationAttributeID-dbd80aae5e1a410a9e7eccdbabe22510",
                 "6837b72c0e7096cf277e95a1feaffb8e0c62128c3e72b03c68f3b8932c659443"),
            "419dfcc1b98559da64f71d9c69b183434fe783ef7bccbb80705fdb30b69e2c9b" =>
                ("stop-6442-rangeAttributeID-facb8dd941a943968ec521bdea3417cf",
                 "b3764f96d61532e24d6237ce58c1c54957a7dd85f263b2d68683e7050cd42a76"),
            _ => throw new InvalidOperationException("Readonly T191 store requires a reviewed full content key.")
        };
        var archived = Path.Combine(Path.GetFullPath(root), caseName);
        var directory = Path.Combine(archived, "store");
        var archive = Path.Combine(archived, "store-input.zip");
        var manifestPath = Path.Combine(directory, "manifest.json");
        Assert.Equal(manifestHash, SdeCompiler.FileHash(manifestPath));
        var manifest = NEngine.Core.Wire.Read<SdeManifest>(manifestPath);
        Assert.Equal(source, manifest.Source);
        Assert.Equal(source.Bytes, new FileInfo(archive).Length);
        Assert.Equal(source.Sha256, SdeCompiler.FileHash(archive));
        // Store() always constructs a fresh SdeStore, retaining every original table/index/coverage hash check.
        // Each fixture retains its own freshly admitted Data, Records, instances and live Same assertions.
        return new(directory, archive, source.Sha256, Readonly: true);
    }

    internal void Save(string name, object? value)
    {
        if (name == "absence-contract.json") absenceDiagnostics = value;
        if (name == "store-identity.json") storeDiagnostics = value;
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
                publicDiagnostics, compileDiagnostics, nativeDiagnostics, absenceDiagnostics, storeDiagnostics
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
