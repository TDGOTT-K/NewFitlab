using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal static class BayApproved
{
    internal const string Target =
        "tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneBayReference/Approved/.bundle";
    // Set only after an independent coordinator decision approves the concrete complete candidate.
    internal const string ManifestHash = "UNAPPROVED";
    internal static string Bundle => Path.Combine(StaticDataFixture.Root, Target);

    internal static JsonObject Read(string name) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(Bundle, name)))!
        .AsObject();

    internal static JsonObject Verify(string bundle)
    {
        var manifestBytes = File.ReadAllBytes(Path.Combine(bundle, "manifest.json"));
        Assert.Equal(ManifestHash, StaticDataFixture.Hash(manifestBytes));
        var manifest = JsonNode.Parse(manifestBytes)!.AsObject();
        Assert.Equal(1, manifest["format"]!.GetValue<int>());
        Assert.Equal("candidate", manifest["status"]!.GetValue<string>());
        Assert.Equal("historical_capture_attestation", manifest["runtime_evidence"]!.GetValue<string>());
        var files = manifest["files"]!.AsArray();
        var expected = new List<string> { "manifest.json", "approval.json", "publication.json" };
        foreach (var entry in files)
        {
            var name = entry!["stored"]!.GetValue<string>();
            Assert.DoesNotContain(name, expected); expected.Add(name);
            var bytes = File.ReadAllBytes(SafePath(bundle, name));
            Assert.Equal(entry["bytes"]!.GetValue<long>(), bytes.LongLength);
            Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
        }
        Assert.Equal(expected.Order(StringComparer.Ordinal), Directory.GetFiles(bundle, "*",
                SearchOption.AllDirectories).Select(p => Path.GetRelativePath(bundle, p).Replace('\\', '/'))
            .Order(StringComparer.Ordinal));
        var identity = manifest["identity"]!.AsObject();
        var complete = new List<string>();
        foreach (var group in new[] { "inputs", "runtime" })
            foreach (var entry in identity[group]!.AsArray())
            {
                var path = entry!["path"]!.GetValue<string>();
                var stored = group + "/" + path;
                var member = Assert.Single(files, e => e!["stored"]!.GetValue<string>() == stored)!;
                complete.Add(stored);
                foreach (var (key, value) in entry.AsObject()) BayJson.Equal(value, member[key], stored + "/" + key);
                Assert.Equal(group, member["group"]!.GetValue<string>());
            }
        foreach (var entry in manifest["observations"]!.AsArray())
        {
            var stored = "observations/" + entry!["path"]!.GetValue<string>();
            var member = Assert.Single(files, e => e!["stored"]!.GetValue<string>() == stored)!;
            complete.Add(stored);
            foreach (var (key, value) in entry.AsObject()) BayJson.Equal(value, member[key], stored + "/" + key);
            Assert.Equal("observations", member["group"]!.GetValue<string>());
        }
        Assert.Equal(files.Select(e => e!["stored"]!.GetValue<string>()), complete);
        var planEntry = Assert.Single(identity["inputs"]!.AsArray(), e => e!["role"]!.GetValue<string>() == "plan")!;
        var planPath = SafePath(bundle, "inputs/" + planEntry["path"]!.GetValue<string>());
        BayJson.Equal(manifest["plan"], JsonNode.Parse(File.ReadAllBytes(planPath)), "historical-plan");
        var run = JsonNode.Parse(File.ReadAllBytes(Path.Combine(bundle, "observations/run.json")))!;
        BayJson.Equal(identity, run["identity"], "historical-run-identity");
        Assert.Equal(0, run["exit_code"]!.GetValue<int>());
        Assert.True(run["runtime_verified_by_capture"]!.GetValue<bool>());
        Assert.NotEmpty(run["command"]!.AsArray());
        var approvalBytes = File.ReadAllBytes(Path.Combine(bundle, "approval.json"));
        var approval = JsonNode.Parse(approvalBytes)!;
        Assert.Equal(1, approval["format"]!.GetValue<int>());
        Assert.Equal("coordinator", approval["author"]!.GetValue<string>());
        Assert.Equal(ManifestHash, approval["manifest_sha256"]!.GetValue<string>());
        Assert.Equal(Target, approval["target"]!.GetValue<string>());
        Assert.StartsWith("Board ", approval["decision"]!.GetValue<string>());
        var publication = JsonNode.Parse(File.ReadAllBytes(Path.Combine(bundle, "publication.json")))!;
        BayJson.Equal(approval, publication["approval"], "publication-approval");
        Assert.Equal(approvalBytes.LongLength, publication["approval_file"]!["bytes"]!.GetValue<long>());
        Assert.Equal(StaticDataFixture.Hash(approvalBytes),
            publication["approval_file"]!["sha256"]!.GetValue<string>());
        return manifest;
    }

    private static string SafePath(string bundle, string name)
    {
        Assert.DoesNotContain("\\", name); Assert.DoesNotContain(":", name);
        Assert.DoesNotContain("..", name.Split('/')); Assert.False(Path.IsPathRooted(name));
        var path = Path.GetFullPath(Path.Combine(bundle, name));
        Assert.StartsWith(Path.GetFullPath(bundle) + Path.DirectorySeparatorChar, path,
            StringComparison.OrdinalIgnoreCase);
        return path;
    }
}
