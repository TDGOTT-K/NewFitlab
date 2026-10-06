using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference.Consumer;

internal static class ApprovedBayBundle
{
    internal const string Relative =
        "tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneBayReference/Approved/.bundle";
    internal const string ManifestHash = "6f41b0e6ba3bff39ec113d1698bded4ce26fb9bef239792c75411c1e8745cd7d";
    internal const string ApprovalHash = "3b1e60b8d30d1e77c31790b140f0baa39d7211fd29d7524d9be8b351322766ec";
    internal const string PublicationHash = "9cb1a6a337289574bbf2a793f5a2453041fc38c978f0e95d64db48c585d8acb5";
    internal static string Root => Path.Combine(StaticDataFixture.Root, Relative);
    internal static string CasePath(string id, string name) => Path.Combine(Root, "observations/cases", id, name);
    internal static JsonObject Read(string name, string? root = null)
        => ApprovedBayJson.Read(Path.Combine(root ?? Root, name));
    internal static string Hash(string path)
    { using var stream = File.OpenRead(path); return Convert.ToHexStringLower(SHA256.HashData(stream)); }

    internal static void Verify(string? directory = null)
    {
        var root = directory ?? Root;
        Assert.Equal(ManifestHash, Hash(Path.Combine(root, "manifest.json")));
        VerifyApproval(root);
        var manifest = Read("manifest.json", root);
        Assert.Equal(1, manifest["format"]!.GetValue<int>());
        Assert.Equal("candidate", manifest["status"]!.GetValue<string>());
        Assert.Equal(2731, manifest["identity"]!["inputs"]!.AsArray().Count);
        Assert.Equal(14, manifest["identity"]!["runtime"]!.AsArray().Count);
        Assert.Equal(3004, manifest["observations"]!.AsArray().Count);
        var inventory = new JsonArray();
        foreach (var group in new[] { "inputs", "runtime" })
            foreach (var item in manifest["identity"]![group]!.AsArray())
            {
                var entry = item!.DeepClone().AsObject();
                entry["stored"] = group + "/" + entry["path"]!.GetValue<string>();
                entry["group"] = group; inventory.Add(entry);
            }
        foreach (var item in manifest["observations"]!.AsArray())
        {
            var entry = item!.DeepClone().AsObject();
            entry["stored"] = "observations/" + entry["path"]!.GetValue<string>();
            entry["group"] = "observations"; inventory.Add(entry);
        }
        Assert.Equal(5749, inventory.Count);
        ApprovedBayJson.Equal(manifest["files"], inventory, "complete-member-inventory");
        var names = new List<string> { "manifest.json", "approval.json", "publication.json" };
        foreach (var item in inventory)
        {
            var name = item!["stored"]!.GetValue<string>();
            VerifyFile(root, name, item); names.Add(name);
        }
        Assert.Equal(5752, names.Count);
        Assert.Equal(names.Order(StringComparer.Ordinal), Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(root, p).Replace('\\', '/')).Order(StringComparer.Ordinal));
        var run = Read("observations/run.json", root);
        ApprovedBayJson.Equal(manifest["identity"], run["identity"], "original-run-identity");
        Assert.True(run["runtime_verified_by_capture"]!.GetValue<bool>());
        Assert.Equal(0, run["exit_code"]!.GetValue<int>()); Assert.NotEmpty(run["command"]!.AsArray());
        ApprovedBayJson.Equal(manifest["plan"], Read("inputs/" + manifest["plan_path"]!.GetValue<string>(), root),
            "sealed-original-plan");
        Assert.Equal(new[] { "auxiliary", "capture", "input", "lock", "oracle", "schema" },
            manifest["plan"]!["dependencies"]!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
        ApprovedBayHistory.Verify(root, manifest);
    }

    internal static void VerifyApproval(string root)
    {
        Assert.Equal(ApprovalHash, Hash(Path.Combine(root, "approval.json")));
        Assert.Equal(PublicationHash, Hash(Path.Combine(root, "publication.json")));
        var approval = Read("approval.json", root); var publication = Read("publication.json", root);
        Assert.Equal("coordinator", approval["author"]!.GetValue<string>());
        Assert.Contains("workboard message 1303", approval["decision"]!.GetValue<string>());
        Assert.Equal(Relative, approval["target"]!.GetValue<string>());
        Assert.Equal(ManifestHash, approval["manifest_sha256"]!.GetValue<string>());
        ApprovedBayJson.Equal(approval, publication["approval"], "original-approval-publication-binding");
        VerifyFile(root, "approval.json", publication["approval_file"]!);
    }

    internal static void VerifyFile(string root, string name, JsonNode entry)
    {
        Assert.False(Path.IsPathRooted(name)); Assert.DoesNotContain("..", name.Split('/'));
        Assert.DoesNotContain('\\', name);
        var path = root;
        Assert.Equal(0, (int)(File.GetAttributes(path) & FileAttributes.ReparsePoint));
        foreach (var part in name.Split('/'))
        {
            path = Path.Combine(path, part);
            Assert.Equal(0, (int)(File.GetAttributes(path) & FileAttributes.ReparsePoint));
        }
        Assert.Equal(entry["bytes"]!.GetValue<long>(), new FileInfo(path).Length);
        Assert.Equal(entry["sha256"]!.GetValue<string>(), Hash(path));
    }
}
