using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.EveStaticData;

internal sealed class StaticDataFixture
{
    internal const string Commit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8";
    internal const string Archive = "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2";
    internal const string SourceHash = "a02b4ecad466e3e80e7f40ab7d7e8474c55a508b5be21757fa34a8bf739310a6";
    internal static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(directory.FullName, "global.json"))) directory = directory.Parent!;
            return directory.FullName;
        }
    }
    internal static string DirectoryPath => Path.Combine(Root, "tests/fixtures/eve-static-data");
    internal static string MainPath(string table) => "tests/fixtures/eve-static-3503375/" + table + ".jsonl";
    internal Dictionary<string, byte[]> Content { get; } = new(StringComparer.Ordinal);
    internal JsonObject Manifest { get; }
    internal byte[] ManifestBytes { get; private set; }
    internal EveStaticDataBinding Binding { get; private set; }
    internal List<EveStaticDataFile> Files => Content.Select(p => new EveStaticDataFile(p.Key, p.Value)).ToList();

    internal StaticDataFixture(bool control = false)
    {
        ManifestBytes = File.ReadAllBytes(Path.Combine(DirectoryPath, "manifest.json"));
        Manifest = JsonNode.Parse(ManifestBytes)!.AsObject();
        foreach (var file in Manifest["files"]!.AsArray())
        {
            var path = file!["path"]!.GetValue<string>();
            Content.Add(path, File.ReadAllBytes(Path.Combine(DirectoryPath, "files", path)));
        }
        Binding = Expected(ManifestBytes);
        if (!control) return;
        foreach (var path in Content.Keys.ToArray()) Content[path] = [];
        var rows = JsonNode.Parse(File.ReadAllBytes(Path.Combine(DirectoryPath, "minimal-control.json")))!.AsObject();
        foreach (var (table, array) in rows)
            Set(table, string.Join("\n", array!.AsArray().Select(row => row!.ToJsonString())) + "\n");
        Seal();
    }
    internal static EveStaticDataBinding Expected(byte[] json) => new("eve-static-data-subset-v1",
        Commit, 3503375, Archive, Hash(json));
    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    internal static string Blob(byte[] bytes) => Convert.ToHexStringLower(SHA1.HashData(
        Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0").Concat(bytes).ToArray()));
    internal void Set(string table, string raw) => Content[MainPath(table)] = Encoding.UTF8.GetBytes(raw);
    internal JsonObject Row(string table, int index = 0)
        => JsonNode.Parse(Lines(Content[MainPath(table)])[index])!.AsObject();
    internal void Row(string table, JsonObject row, int index = 0)
    {
        var lines = Lines(Content[MainPath(table)]); lines[index] = row.ToJsonString();
        Set(table, string.Join("\n", lines) + "\n");
    }
    internal static List<string> Lines(byte[] bytes)
    {
        using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
        var result = new List<string>();
        while (reader.ReadLine() is { } line) if (!string.IsNullOrWhiteSpace(line)) result.Add(line);
        return result;
    }
    internal void Seal(bool provenance = true)
    {
        if (provenance)
            foreach (var path in Content.Keys.Where(p => p.EndsWith("provenance.json", StringComparison.Ordinal)))
            {
                var prefix = path[..(path.LastIndexOf('/') + 1)];
                var siblings = Content.Keys.Where(p => p.StartsWith(prefix, StringComparison.Ordinal)
                    && p.EndsWith(".jsonl", StringComparison.Ordinal)).ToList();
                var prov = new JsonObject { ["buildNumber"] = 3503375, ["originalArchiveSha256"] = Archive };
                if (siblings.Count == 1)
                {
                    var ids = Lines(Content[siblings[0]]).Select(l => JsonNode.Parse(l)!["_key"]!.GetValue<int>());
                    prov["ids"] = new JsonArray(ids.Select(i => (JsonNode?)JsonValue.Create(i)).ToArray());
                    prov["sha256"] = Hash(Content[siblings[0]]);
                }
                else
                {
                    var tables = new JsonObject();
                    foreach (var file in siblings)
                        tables[Path.GetFileNameWithoutExtension(file)] = new JsonObject
                        { ["records"] = Lines(Content[file]).Count, ["sha256"] = Hash(Content[file]) };
                    prov["tables"] = tables;
                }
                Content[path] = Encoding.UTF8.GetBytes(prov.ToJsonString());
            }
        foreach (var file in Manifest["files"]!.AsArray())
        {
            var bytes = Content[file!["path"]!.GetValue<string>()];
            file["bytes"] = bytes.Length; file["sha256"] = Hash(bytes); file["gitBlob"] = Blob(bytes);
        }
        RehashManifest();
    }
    internal void RehashManifest(bool subset = true)
    {
        if (subset)
        {
            var material = Manifest["files"]!.AsArray()
                .OrderBy(f => f!["path"]!.GetValue<string>(), StringComparer.Ordinal)
                .Select(f => f!["path"]!.GetValue<string>() + "\0" + f["bytes"]!.GetValue<int>()
                    + "\0" + f["sha256"]!.GetValue<string>() + "\n");
            Manifest["subsetSha256"] = Hash(Encoding.UTF8.GetBytes(string.Concat(material)));
        }
        ManifestBytes = Encoding.UTF8.GetBytes(Manifest.ToJsonString());
        Binding = Expected(ManifestBytes);
    }
    internal EveStaticDataResult Compile() => EveStaticDataAdmission.Compile(ManifestBytes, Files, Binding);
    internal AdmittedEveStaticData Admit()
    {
        var result = Compile(); Assert.Null(result.Error); return Assert.IsType<AdmittedEveStaticData>(result.Data);
    }
    internal static void Bits(double? expected, double? actual)
    {
        Assert.Equal(expected.HasValue, actual.HasValue);
        if (expected.HasValue) Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Value),
            BitConverter.DoubleToInt64Bits(actual!.Value));
    }
    internal static int? OptionalId(JsonElement raw, string field)
        => raw.TryGetProperty(field, out var value) ? value.GetInt32() : null;
    internal static double? OptionalNumber(JsonElement raw, string field)
        => raw.TryGetProperty(field, out var value) ? value.GetDouble() : null;
}
