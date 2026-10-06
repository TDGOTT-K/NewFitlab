using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

internal sealed class MissileSpecializationFixture : IDisposable
{
    private sealed record ImportedStore(string Directory, string Archive, string Sha256);
    private static readonly ConcurrentDictionary<string, Lazy<ImportedStore>> Imports = new();
    internal const string Base = "91348d00addd96081930c5e1f23a3bea02920416";
    internal const string Preflight = "6894f15ad5139566279b7325974977d4e39f77e7";
    internal const string OriginalManifest = "7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646";
    internal StaticDataFixture Files { get; }
    internal AdmittedEveStaticData Data { get; }
    internal EveFitInstancePlan Plan { get; }
    internal SdeStore Store { get; }
    internal byte[] Input { get; }
    internal string DirectoryPath { get; }
    private MissileSpecializationNativeEvidence? nativeEvidence;
    private readonly List<Action> pending = [];
    private readonly bool captureSuccess = Environment.GetEnvironmentVariable("NENGINE_CAPTURE_SUCCESS") == "1";
    private bool completed;
    private bool disposed;

    internal MissileSpecializationFixture(string id, StaticDataFixture files, JsonObject request)
    {
        DirectoryPath = Path.Combine(StaticDataFixture.Root, "docs/requests/T177/testing/runtime",
            id + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
        try
        {
            var original = new StaticDataFixture();
            Assert.Equal(OriginalManifest, StaticDataFixture.Hash(original.ManifestBytes));
            Assert.Equal(31, original.Content.Count);
            foreach (var entry in original.Manifest["files"]!.AsArray())
            {
                var path = entry!["path"]!.GetValue<string>();
                Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(original.Content[path]));
            }
            var altered = original.Content.Keys.Where(path =>
                !original.Content[path].AsSpan().SequenceEqual(files.Content[path])).ToArray();
            var controlled = altered.Length != 0;
            if (controlled) files.Seal();
            Files = files;
            Input = InstanceFixture.Bytes(request);
            WriteBytes("original-manifest.json", original.ManifestBytes);
            WriteBytes("derived-manifest.json", files.ManifestBytes);
            WriteBytes("original-request.json", OriginalRequest());
            WriteBytes("derived-request.json", Input);
            var inventory = new List<object>();
            foreach (var (path, bytes) in original.Content)
            {
                WriteBytes("original/files/" + path, bytes);
                WriteBytes("derived/files/" + path, files.Content[path]);
                inventory.Add(new { path, originalSha256 = StaticDataFixture.Hash(bytes),
                    derivedSha256 = StaticDataFixture.Hash(files.Content[path]),
                    altered = !bytes.AsSpan().SequenceEqual(files.Content[path]),
                    originalOccurrences = Occurrences(path, bytes),
                    derivedOccurrences = Occurrences(path, files.Content[path]) });
            }
            WriteReference("input-provenance.json", new
            {
                id, authorBase = Base, preflight = Preflight, source = StaticDataFixture.Commit,
                label = controlled ? "ADMITTED CONTROLLED SDE; ALL DERIVED OCCURRENCES RETAINED"
                    : "NATURAL ORIGINAL SDE; REQUEST-ONLY VARIANT",
                originalRequestSha256 = StaticDataFixture.Hash(OriginalRequest()),
                derivedRequestSha256 = StaticDataFixture.Hash(Input), originalChangedSdePaths = altered,
                files = inventory
            });
            Data = files.Admit();
            var admitted = EveFitInstanceAdmission.Compile(Input, Data);
            Assert.Null(admitted.Error);
            Plan = Assert.IsType<EveFitInstancePlan>(admitted.Plan);
            Store = CreateStore();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal static byte[] OriginalRequest() => File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/Dogma/Fixtures/caracal-heavy-example-skills.request.json"));

    internal static JsonObject Natural(int targets = 1, int level = 1)
    {
        var request = JsonNode.Parse(OriginalRequest())!.AsObject();
        Assert.Equal(5, request["skills"]!["3319"]!.GetValue<int>());
        Assert.Equal(5, request["skills"]!["3324"]!.GetValue<int>());
        request["skills"]!["20211"] = level;
        for (var i = 0; i < targets; i++)
        {
            Assert.Equal(501, request["items"]![i]!["typeId"]!.GetValue<int>());
            Assert.Equal(209, request["items"]![i]!["chargeTypeId"]!.GetValue<int>());
            request["items"]![i]!["typeId"] = 2410;
        }
        return request;
    }

    internal static JsonObject ForSkill(StaticDataFixture files, int skill, int level)
    {
        var request = Natural(level: level);
        request["skills"]!.AsObject().Remove("20211");
        request["skills"]![skill.ToString()] = level;
        Mutate(files, "typeDogma", 2410, row =>
        {
            var required = row["dogmaAttributes"]!.AsArray().Single(a =>
                a!["value"]!.GetValue<double>() == 20211 && a["attributeID"]!.GetValue<int>() is 182 or 183 or 184
                    or 1285 or 1289 or 1290);
            required!["value"] = skill;
        });
        var visited = new HashSet<int>();
        void TrainPrerequisites(int type)
        {
            if (!visited.Add(type)) return;
            var row = Rows(files, "typeDogma").FirstOrDefault(r => r["_key"]!.GetValue<int>() == type);
            if (row is null) return;
            foreach (var attribute in row["dogmaAttributes"]!.AsArray())
                if (attribute!["attributeID"]!.GetValue<int>() is 182 or 183 or 184 or 1285 or 1289 or 1290)
                {
                    var prerequisite = (int)attribute["value"]!.GetValue<double>();
                    if (prerequisite != skill) request["skills"]![prerequisite.ToString()] = 5;
                    TrainPrerequisites(prerequisite);
                }
        }
        TrainPrerequisites(skill);
        return request;
    }

    internal static IEnumerable<JsonObject> Rows(StaticDataFixture files, string table)
        => files.Content.Where(pair => Path.GetFileName(pair.Key) == table + ".jsonl")
            .SelectMany(pair => StaticDataFixture.Lines(pair.Value)).Select(line => JsonNode.Parse(line)!.AsObject());

    internal static void Mutate(StaticDataFixture files, string table, int key, Action<JsonObject> change)
    {
        var matches = 0;
        foreach (var path in files.Content.Keys.Where(p => Path.GetFileName(p) == table + ".jsonl").ToArray())
        {
            var rows = StaticDataFixture.Lines(files.Content[path]);
            var changed = false;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = JsonNode.Parse(rows[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != key) continue;
                change(row); rows[i] = row.ToJsonString(); changed = true; matches++;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join("\n", rows) + "\n");
        }
        Assert.True(matches > 0, table + "/" + key + " absent from original data");
    }

    internal static void AddRequiredSkill(StaticDataFixture files, int type, int skill)
        => Mutate(files, "typeDogma", type, row =>
        {
            var attributes = row["dogmaAttributes"]!.AsArray();
            var ids = attributes.Select(a => a!["attributeID"]!.GetValue<int>()).ToHashSet();
            var pair = new[] { (182, 277), (183, 278), (184, 279), (1285, 1286), (1289, 1287), (1290, 1288) }
                .First(p => !ids.Contains(p.Item1) && !ids.Contains(p.Item2));
            attributes.Add(new JsonObject { ["attributeID"] = pair.Item1, ["value"] = skill });
            attributes.Add(new JsonObject { ["attributeID"] = pair.Item2, ["value"] = 1 });
        });

    internal static void LaterSourceDeclaration(StaticDataFixture files, int skill = 20211)
    {
        var effect = EffectFixture.Effect(999999,
            [EffectFixture.Modifier("itemID", "ItemModifier", 2, 280, 293)]);
        var path = StaticDataFixture.MainPath("dogmaEffects");
        files.Content[path] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files.Content[path])
            + effect.ToJsonString() + "\n");
        Mutate(files, "typeDogma", skill, row => row["dogmaEffects"]!.AsArray().Add(
            new JsonObject { ["effectID"] = 999999, ["isDefault"] = false }));
    }

    private SdeStore CreateStore()
    {
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var (path, bytes) in Files.Content)
        {
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            foreach (var line in StaticDataFixture.Lines(bytes))
            {
                var node = JsonNode.Parse(line)!;
                var key = node["_key"]!.GetValue<int>();
                if (rows.TryGetValue(key, out var previous))
                    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(previous), node), table + "/" + key);
                else rows.Add(key, line);
            }
        }
        var archive = Path.Combine(DirectoryPath, "store-input.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            foreach (var (table, rows) in tables)
            {
                var entry = zip.CreateEntry(table + ".jsonl");
                entry.LastWriteTime = new DateTimeOffset(2026, 9, 10, 11, 9, 4, TimeSpan.Zero);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                foreach (var line in rows.Values) writer.WriteLine(line);
            }
        using var read = ZipFile.OpenRead(archive);
        var source = new SdeSourceLock
        {
            Dataset = "eve-online-sde", BuildNumber = 3503375, ReleaseDate = "2026-09-10T11:09:04Z",
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t177-independent-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Task-local original31 record union or explicitly recorded controlled variant."
        };
        var store = Path.Combine(DirectoryPath, "store");
        // Reuse only an immutable import of the exact same independently assembled archive bytes.
        // Each case still preserves its own original/derived31 files, occurrences and archive.
        var imported = Imports.GetOrAdd(source.Sha256, _ => new Lazy<ImportedStore>(() =>
        {
            SdeCompiler.Import(archive, source, store);
            return new(store, archive, source.Sha256);
        })).Value;
        Assert.Equal(source.Sha256, imported.Sha256);
        Assert.Equal(imported.Sha256, SdeCompiler.FileHash(imported.Archive));
        WriteReference("store-import.json", new
        {
            caseArchive = archive, caseArchiveSha256 = source.Sha256, actualStore = imported.Directory,
            originalImportArchive = imported.Archive, originalImportArchiveSha256 = imported.Sha256,
            reusedIdenticalImport = imported.Directory != store
        });
        return new(imported.Directory);
    }

    private static object[] Occurrences(string path, byte[] bytes)
        => !path.EndsWith(".jsonl", StringComparison.Ordinal) ? []
            : StaticDataFixture.Lines(bytes).Select((line, index) => (object)new
            {
                line = index + 1, key = JsonNode.Parse(line)!["_key"]!.GetValue<int>(), raw = line,
                utf8Sha256 = StaticDataFixture.Hash(Encoding.UTF8.GetBytes(line))
            }).ToArray();

    internal void Write(string name, object? value)
    {
        nativeEvidence ??= new(Data, Path.GetFileName(DirectoryPath), Persist);
        nativeEvidence.Validate(value);
        pending.Add(() => Persist(name, nativeEvidence.Serialize(value)));
    }

    internal void WriteReference(string name, object? value)
        => WriteBytes(name, MissileSpecializationReference.Serialize(value));

    internal void Complete() => completed = true;

    internal void WriteBytes(string relative, byte[] bytes)
        => pending.Add(() => Persist(relative, bytes));

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (!completed || captureSuccess)
        {
            foreach (var save in pending) save();
        }
        else
        {
            if (Directory.Exists(DirectoryPath) && !Directory.EnumerateFileSystemEntries(DirectoryPath).Any())
                Directory.Delete(DirectoryPath);
        }
        pending.Clear();
    }

    private void Persist(string relative, byte[] bytes)
    {
        var path = Path.Combine(DirectoryPath, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }
}
