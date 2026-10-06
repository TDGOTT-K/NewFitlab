using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;

internal sealed class ApprovedEmptyDroneBayFixture
{
    internal const string Relative =
        "tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneBayReference/Approved/.bundle";
    internal static string Root => Path.Combine(StaticDataFixture.Root, Relative);
    internal string Id { get; }
    internal StaticDataFixture Files { get; } = new();
    internal byte[] Input { get; }
    internal JsonObject Observed { get; }
    internal JsonObject Control { get; }
    internal JsonObject Prefix { get; }
    internal bool Overflow => Observed["AnalyzeFailure"]?["ThrowType"]?.GetValue<string>()
        == "System.OverflowException";
    internal bool Rejected => Observed["AnalyzeFailure"] is not null && !Overflow;

    internal ApprovedEmptyDroneBayFixture(string id)
    {
        Id = id; Identity();
        var original = new StaticDataFixture();
        Assert.Equal(original.ManifestBytes, Bytes("observations/cases/original/manifest.json"));
        foreach (var (path, bytes) in original.Content)
            Assert.Equal(bytes, Bytes("observations/cases/original/files/" + path));
        var manifestBytes = CaseBytes("manifest.json");
        var manifest = JsonNode.Parse(manifestBytes)!.AsObject();
        Assert.Equal(31, manifest["files"]!.AsArray().Count);
        Assert.Equal(original.Content.Keys, manifest["files"]!.AsArray()
            .Select(f => f!["path"]!.GetValue<string>()));
        foreach (var file in manifest["files"]!.AsArray())
        {
            var path = file!["path"]!.GetValue<string>(); var bytes = CaseBytes("files/" + path);
            Assert.Equal(file["bytes"]!.GetValue<int>(), bytes.Length);
            Assert.Equal(file["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            Assert.Equal(file["gitBlob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
            Files.Content[path] = bytes;
        }
        if (id != "natural") Files.Seal(provenance: false);
        Assert.Equal(manifestBytes, Files.ManifestBytes);
        Input = CaseBytes("input.json");
        Assert.Equal("40f332eacb199af6147dc16332aadb93b8626d4a3ee762ba9f96158b01c64bad",
            StaticDataFixture.Hash(Input));
        Control = JsonNode.Parse(CaseBytes("control.json"))!.AsObject();
        Assert.Equal(id, Control["Case"]!["Id"]!.GetValue<string>());
        Assert.Equal(StaticDataFixture.Hash(Input), Control["InputSha256"]!.GetValue<string>());
        Assert.Equal(StaticDataFixture.Hash(original.ManifestBytes),
            Control["OriginalManifestSha256"]!.GetValue<string>());
        Assert.Equal(StaticDataFixture.Hash(manifestBytes), Control["DerivedManifestSha256"]!.GetValue<string>());
        foreach (var entry in Control["Changes"]!.AsArray())
        {
            var path = entry!["Path"]!.GetValue<string>(); var line = entry["Line"]!.GetValue<int>();
            Assert.Equal(1, entry["OldOccurrenceCount"]!.GetValue<int>());
            Assert.Equal(1, entry["NewOccurrenceCount"]!.GetValue<int>());
            Assert.Equal(StaticDataFixture.Lines(original.Content[path])[line - 1],
                entry["OldRawLine"]!.GetValue<string>());
            Assert.Equal(StaticDataFixture.Lines(Files.Content[path])[line - 1],
                entry["NewRawLine"]!.GetValue<string>());
        }
        Observed = JsonNode.Parse(CaseBytes("observed.json"))!.AsObject();
        Prefix = (Observed["Analysis"] ?? Read("observations/cases/natural/observed.json")["Analysis"]!)
            .DeepClone().AsObject();
        if (Observed["Analysis"] is null)
        {
            // Range controls leave the entire weapon/resource prefix unchanged except controlled count352.
            var active = Assert.Single(Prefix["Resources"]!.AsArray(),
                r => r!["Id"]!.GetValue<string>() == "activeDrones")!;
            var count = Bits(Count);
            active["Capacity"] = count; active["Remaining"] = count;
        }
        Assert.True(Observed["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(Observed["PublicCompileExecuted"]!.GetValue<bool>());
        Assert.False(Observed["AnalysisCacheEnabled"]!.GetValue<bool>());
    }

    internal double Count => Definition(352)["defaultValue"]!.GetValue<double>();
    internal double Range
    {
        get
        {
            if (Definition(458)["maxAttributeID"] is { } bound)
                return Definition(bound.GetValue<int>())["defaultValue"]!.GetValue<double>();
            var pilot = Record("typeDogma", 1373);
            return Assert.Single(pilot["dogmaAttributes"]!.AsArray(),
                a => a!["attributeID"]!.GetValue<int>() == 458)!["value"]!.GetValue<double>();
        }
    }
    private JsonObject Definition(int id) => Record("dogmaAttributes", id);
    private JsonObject Record(string table, int id) => Assert.Single(Files.Content
        .Where(p => p.Key.EndsWith(".jsonl", StringComparison.Ordinal)
            && (Path.GetFileNameWithoutExtension(p.Key) == table
                || table == "dogmaAttributes" && Path.GetFileNameWithoutExtension(p.Key) == "attributes"))
        .SelectMany(p => StaticDataFixture.Lines(p.Value)).Select(raw => JsonNode.Parse(raw)!.AsObject()),
        row => row["_key"]!.GetValue<int>() == id);
    internal static string Bits(double value) => BitConverter.DoubleToInt64Bits(value)
        .ToString("x16", CultureInfo.InvariantCulture);
    internal static JsonObject Read(string relative) => JsonNode.Parse(Bytes(relative))!.AsObject();
    internal byte[] CaseBytes(string name) => Bytes("observations/cases/" + Id + "/" + name);
    internal static byte[] Bytes(string relative) => File.ReadAllBytes(Path.Combine(Root, relative));
    internal static string Hash(string path)
    { using var file = File.OpenRead(path); return Convert.ToHexStringLower(SHA256.HashData(file)); }

    internal static void Identity()
    {
        Assert.Equal("6f41b0e6ba3bff39ec113d1698bded4ce26fb9bef239792c75411c1e8745cd7d",
            Hash(Path.Combine(Root, "manifest.json")));
        Assert.Equal("3b1e60b8d30d1e77c31790b140f0baa39d7211fd29d7524d9be8b351322766ec",
            Hash(Path.Combine(Root, "approval.json")));
        Assert.Equal("9cb1a6a337289574bbf2a793f5a2453041fc38c978f0e95d64db48c585d8acb5",
            Hash(Path.Combine(Root, "publication.json")));
        Assert.Equal(Relative, Read("approval.json")["target"]!.GetValue<string>());
        Assert.Contains("workboard message 1303", Read("approval.json")["decision"]!.GetValue<string>());
    }

    internal static void AllMembers()
    {
        Identity(); var manifest = Read("manifest.json"); var names = new List<string>();
        Assert.Equal(5749, manifest["files"]!.AsArray().Count);
        foreach (var entry in manifest["files"]!.AsArray())
        {
            var name = entry!["stored"]!.GetValue<string>(); names.Add(name);
            Assert.False(Path.IsPathRooted(name)); Assert.DoesNotContain("..", name.Split('/'));
            var path = Path.Combine(Root, name);
            Assert.Equal(entry["bytes"]!.GetValue<long>(), new FileInfo(path).Length);
            Assert.Equal(entry["sha256"]!.GetValue<string>(), Hash(path));
        }
        names.AddRange(["manifest.json", "approval.json", "publication.json"]);
        Assert.Equal(names.Order(StringComparer.Ordinal), Directory.GetFiles(Root, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Root, p).Replace('\\', '/')).Order(StringComparer.Ordinal));
    }
}
