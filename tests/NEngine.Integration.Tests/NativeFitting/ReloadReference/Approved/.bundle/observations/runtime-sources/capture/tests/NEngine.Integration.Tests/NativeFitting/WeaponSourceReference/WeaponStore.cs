using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

internal static class WeaponStore
{
    internal static void Save(string output, string source, StaticDataFixture files)
    {
        var target = Path.Combine(output, "store");
        Directory.CreateDirectory(target);
        var identities = new List<object>();
        foreach (var path in Directory.GetFiles(source, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(source, path).Replace('\\', '/');
            var destination = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(path, destination, overwrite: false);
            identities.Add(new { Path = relative, Bytes = new FileInfo(path).Length,
                Sha256 = WeaponCapture.Hash(path) });
        }
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        var merge = new List<object>();
        foreach (var file in files.Manifest["files"]!.AsArray())
        {
            var path = file!["path"]!.GetValue<string>();
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var records)) tables.Add(table, records = []);
            var lineNumber = 0;
            using var reader = new StringReader(Encoding.UTF8.GetString(files.Content[path]));
            while (reader.ReadLine() is { } line)
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line)) continue;
                var row = JsonNode.Parse(line)!;
                var id = row["_key"]!.GetValue<int>();
                var duplicate = records.TryGetValue(id, out var first);
                if (duplicate) Assert.True(JsonNode.DeepEquals(JsonNode.Parse(first!), row));
                else records.Add(id, line);
                merge.Add(new { Table = table, Id = id, File = path, Line = lineNumber, Duplicate = duplicate });
            }
        }
        using var archive = ZipFile.OpenRead(Path.Combine(target, "fixture.zip"));
        Assert.Equal(tables.Keys.Select(t => t + ".jsonl"), archive.Entries.Select(e => e.FullName));
        foreach (var entry in archive.Entries)
        {
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            var content = reader.ReadToEnd();
            var expected = string.Concat(tables[Path.GetFileNameWithoutExtension(entry.FullName)].Values
                .Select(line => line + Environment.NewLine));
            Assert.Equal(expected, content);
            // Frozen SdeCompiler.Import writes each unchanged record with an explicit LF (Sde.cs 92).
            var imported = Encoding.UTF8.GetBytes(string.Concat(
                tables[Path.GetFileNameWithoutExtension(entry.FullName)].Values.Select(line => line + "\n")));
            Assert.Equal(imported, File.ReadAllBytes(Path.Combine(target, "data", entry.FullName)));
        }
        WeaponCapture.Write(output, "store-identity.json", new { Kind = "test-only derived 31-file ZIP",
            Files = identities, MergeOrder = merge, Entries = archive.Entries.Select(e => new
            { e.FullName, e.Length, e.CompressedLength, Sha256 = EntryHash(e) }) });
    }

    private static string EntryHash(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(stream));
    }
}
