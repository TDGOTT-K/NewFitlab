using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference.Consumer;

public sealed class EmptyDroneBayCorruptionTests
{
    [Theory]
    [InlineData("field")]
    [InlineData("null")]
    [InlineData("bits")]
    [InlineData("minus-zero")]
    [InlineData("array-order")]
    [InlineData("object-order")]
    [InlineData("weapon-order")]
    [InlineData("message")]
    [InlineData("occurrence")]
    [InlineData("source-line")]
    [InlineData("source-order")]
    public void Object_comparison_rejects_real_mutated_observation_or_source_without_a_hash_shortcut(string mutation)
    {
        var id = mutation == "minus-zero" ? "final-minus-zero" : mutation == "message" ? "range-over" : "natural";
        var control = mutation is "occurrence" or "source-line" or "source-order";
        if (control) id = "count-over-final-negative";
        var expected = ApprovedBayJson.Read(ApprovedBayBundle.CasePath(id, control ? "control.json" : "observed.json"));
        var actual = expected.DeepClone().AsObject();
        switch (mutation)
        {
            case "field": Assert.True(actual["Analysis"]!.AsObject().Remove("Resources")); break;
            case "null": Assert.Null(actual["AnalyzeFailure"]); actual["AnalyzeFailure"] = new JsonObject(); break;
            case "bits": actual["Analysis"]!["DroneBay"]!["ControlRangeMeters"] = "40d3880000000001"; break;
            case "minus-zero":
                Assert.Equal("8000000000000000", actual["Analysis"]!["DroneBay"]!["ControlRangeMeters"]!
                    .GetValue<string>());
                actual["Analysis"]!["DroneBay"]!["ControlRangeMeters"] = "0000000000000000"; break;
            case "array-order": Swap(actual["Analysis"]!["Resources"]!.AsArray()); break;
            case "object-order": Reverse(actual["Analysis"]!.AsObject()); break;
            case "weapon-order": Reverse(actual["Analysis"]!["Weapons"]!.AsObject()); break;
            case "message": actual["CompileFailure"]!["Message"] = "changed original message"; break;
            case "occurrence": actual["Changes"]![0]!["NewOccurrenceCount"] = 2; break;
            case "source-line": actual["Changes"]![0]!["OldRawLine"] = "changed raw source occurrence"; break;
            case "source-order": Swap(actual["Changes"]!.AsArray()); break;
        }
        using var copy = new MutationCopy();
        var path = copy.Write("mutated.json", JsonSerializer.SerializeToUtf8Bytes(actual, ApprovedBayJson.Options));
        var fromDisk = ApprovedBayJson.Read(path);
        // This rejection executes the complete recursive object comparator, without consulting any SHA.
        Assert.ThrowsAny<XunitException>(() => ApprovedBayJson.Equal(expected, fromDisk, mutation));
        Assert.ThrowsAny<XunitException>(() => ApprovedBayJson.Bytes(path, expected));
        copy.Complete();
    }

    [Theory]
    [InlineData("target")]
    [InlineData("decision")]
    [InlineData("manifest")]
    [InlineData("publication")]
    public void Original_approval_and_publication_binding_reject_real_temporary_corruption(string mutation)
    {
        using var copy = new MutationCopy();
        copy.Clone("approval.json"); copy.Clone("publication.json");
        ApprovedBayBundle.VerifyApproval(copy.Root);
        var name = mutation == "publication" ? "publication.json" : "approval.json";
        var node = ApprovedBayBundle.Read(name, copy.Root);
        if (mutation == "publication") node["approval"]!["target"] = "tests/another/.bundle";
        else node[mutation == "target" ? "target" : mutation == "decision" ? "decision" : "manifest_sha256"]
            = mutation == "target" ? "tests/another/.bundle" : "changed";
        copy.Write(name, JsonSerializer.SerializeToUtf8Bytes(node));
        Assert.ThrowsAny<XunitException>(() => ApprovedBayBundle.VerifyApproval(copy.Root));
        copy.Complete();
    }

    [Fact]
    public void Sealed_member_rejects_changed_actual_bytes()
    {
        using var copy = new MutationCopy();
        var entry = ApprovedBayBundle.Read("manifest.json")["files"]!.AsArray()
            .First(p => p!["stored"]!.GetValue<string>().EndsWith("/input.json", StringComparison.Ordinal))!;
        var name = entry["stored"]!.GetValue<string>(); copy.Clone(name);
        ApprovedBayBundle.VerifyFile(copy.Root, name, entry);
        var bytes = File.ReadAllBytes(Path.Combine(copy.Root, name)); bytes[0] ^= 1;
        copy.Write(name, bytes);
        Assert.ThrowsAny<XunitException>(() => ApprovedBayBundle.VerifyFile(copy.Root, name, entry));
        copy.Complete();
    }

    [Fact]
    public void Historical_dll_with_another_actual_pdb_is_rejected_by_PE_identity_not_only_hashes()
    {
        var runtime = ApprovedBayBundle.Read("manifest.json")["identity"]!["runtime"]!.AsArray();
        string Find(string slot) => Assert.Single(runtime, p => p!["slot"]!.GetValue<string>() == slot)!
            ["path"]!.GetValue<string>();
        using var copy = new MutationCopy();
        var dll = copy.Clone("runtime/" + Find("capture.dll"));
        var pdb = copy.Clone("runtime/" + Find("capture.pdb"));
        ApprovedBayHistory.PairIdentity(dll, pdb);
        var wrong = copy.Clone("runtime/" + Find("admission.pdb"));
        Assert.ThrowsAny<XunitException>(() => ApprovedBayHistory.PairIdentity(dll, wrong));
        copy.Complete();
    }

    private static void Swap(JsonArray array)
    {
        Assert.True(array.Count >= 2); var first = array[0]!.DeepClone(); var second = array[1]!.DeepClone();
        Assert.False(JsonNode.DeepEquals(first, second)); array[0] = second; array[1] = first;
    }
    private static void Reverse(JsonObject map)
    {
        var fields = map.Reverse().Select(p => (p.Key, Value: p.Value?.DeepClone())).ToArray();
        Assert.True(fields.Length >= 2); map.Clear(); foreach (var (key, value) in fields) map.Add(key, value);
    }

    private sealed class MutationCopy : IDisposable
    {
        internal string Root { get; } = Path.Combine(StaticDataFixture.Root, "artifacts/T174-negative",
            Guid.NewGuid().ToString("N"));
        private bool completed;
        internal string Write(string name, byte[] bytes)
        {
            var path = Path.Combine(Root, name); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes); return path;
        }
        internal string Clone(string name)
            => Write(name, File.ReadAllBytes(Path.Combine(ApprovedBayBundle.Root, name)));
        internal void Complete() => completed = true;
        public void Dispose() { if (completed) Directory.Delete(Root, recursive: true); }
    }
}
