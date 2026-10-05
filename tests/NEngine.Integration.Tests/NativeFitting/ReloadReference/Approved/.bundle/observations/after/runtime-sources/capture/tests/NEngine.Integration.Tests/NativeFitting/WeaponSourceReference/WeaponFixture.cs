using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

// Same first-record merge as EffectFixture; consumes exact admitted bytes without rewriting provenance.
internal sealed class WeaponFixture : IDisposable
{
    internal string DirectoryPath { get; } = Path.Combine(StaticDataFixture.Root,
        "artifacts/T155", Guid.NewGuid().ToString("N"));
    internal AdmittedEveStaticData Data { get; }
    internal EveFitInstancePlan Plan { get; }
    internal SdeStore Store { get; }

    internal WeaponFixture(StaticDataFixture files, byte[] input)
    {
        Data = files.Admit();
        var result = EveFitInstanceAdmission.Compile(input, Data);
        Assert.Null(result.Error); Plan = Assert.IsType<EveFitInstancePlan>(result.Plan);
        WeaponSourceAssertions.Verify(Plan, files, input);
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var file in files.Manifest["files"]!.AsArray())
        {
            var path = file!["path"]!.GetValue<string>();
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            foreach (var line in StaticDataFixture.Lines(files.Content[path]))
            {
                var node = JsonNode.Parse(line)!;
                var id = node["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var existing))
                    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(existing), node));
                else rows.Add(id, line);
            }
        }
        Directory.CreateDirectory(DirectoryPath);
        var archive = Path.Combine(DirectoryPath, "fixture.zip");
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
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t155-sealed-record-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Test-only derived T113 original files; not the official archive.",
        };
        var output = Path.Combine(DirectoryPath, "data");
        SdeCompiler.Import(archive, source, output); Store = new(output);
    }

    public void Dispose() => Directory.Delete(DirectoryPath, true);
}
