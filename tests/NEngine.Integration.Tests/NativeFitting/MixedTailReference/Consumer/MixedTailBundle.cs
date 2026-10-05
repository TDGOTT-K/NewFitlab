using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

internal static class MixedTailBundle
{
    // The standard SDK excludes dot directories from its Compile glob; originals remain byte-for-byte files.
    internal const string Relative =
        "tests/NEngine.Integration.Tests/NativeFitting/MixedTailReference/Approved/.bundle";
    internal static string DirectoryPath => Path.Combine(StaticDataFixture.Root, Relative);
    internal static JsonObject Read(string relative)
        => JsonNode.Parse(File.ReadAllBytes(Path.Combine(DirectoryPath, relative)))!.AsObject();

    internal static void Verify()
    {
        Assert.True(Directory.Exists(DirectoryPath), "The complete reference requires coordinator publication.");
        var manifest = Read("manifest.json");
        Assert.Equal(1, manifest["format"]!.GetValue<int>());
        Assert.Equal("candidate", manifest["status"]!.GetValue<string>());
        var publication = Read("publication.json");
        var approval = Read("approval.json");
        HullJson.Equal(approval, publication["approval"], "publication/approval");
        Assert.Equal("coordinator", approval["author"]!.GetValue<string>());
        Assert.NotEmpty(approval["decision"]!.GetValue<string>());
        Assert.Equal(Relative, approval["target"]!.GetValue<string>());
        Assert.Equal(MixedTailRuntime.Hash(Path.Combine(DirectoryPath, "manifest.json")),
            approval["manifest_sha256"]!.GetValue<string>());
        FileEntry("approval.json", publication["approval_file"]!);
        var expected = new List<string> { "manifest.json", "publication.json", "approval.json" };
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
        HullJson.Equal(manifest["files"], inventory, "manifest/complete-inventory");
        foreach (var entry in inventory)
        {
            var stored = entry!["stored"]!.GetValue<string>();
            Assert.DoesNotContain("..", stored.Split('/'));
            Assert.False(Path.IsPathRooted(stored));
            FileEntry(stored, entry); expected.Add(stored);
        }
        var actual = Directory.GetFiles(DirectoryPath, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(DirectoryPath, p).Replace('\\', '/')).Order(StringComparer.Ordinal);
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual);
        var plan = manifest["plan_path"]!.GetValue<string>();
        HullJson.Equal(manifest["plan"], Read("inputs/" + plan), "manifest/sealed-plan");
        var run = Read("observations/run.json");
        HullJson.Equal(manifest["identity"], run["identity"], "manifest/historical-run-identity");
        Assert.True(run["runtime_verified_by_capture"]!.GetValue<bool>());
        Assert.Equal(0, run["exit_code"]!.GetValue<int>());
        Assert.NotEmpty(run["command"]!.AsArray());
        VerifyPdbs(manifest);
    }

    private static void FileEntry(string stored, JsonNode entry)
    {
        var path = Path.Combine(DirectoryPath, stored);
        RuntimeFile(path, entry);
    }

    private static void VerifyPdbs(JsonObject manifest)
    {
        var before = Read("observations/runtime-before.json")["Pairs"]!.AsArray();
        var after = Read("observations/runtime-after.json")["Pairs"]!.AsArray();
        HullJson.Equal(before, after, "runtime/before-after");
        Assert.Equal(7, before.Count);
        foreach (var runtime in manifest["identity"]!["runtime"]!.AsArray())
        {
            if (!runtime!["slot"]!.GetValue<string>().EndsWith(".dll", StringComparison.Ordinal)) continue;
            var dll = Path.Combine(DirectoryPath, "runtime", runtime["path"]!.GetValue<string>());
            using var stream = File.OpenRead(dll);
            using var pe = new PEReader(stream);
            using var symbols = File.OpenRead(Path.ChangeExtension(dll, ".pdb"));
            using var provider = MetadataReaderProvider.FromPortablePdbStream(symbols);
            var reader = provider.GetMetadataReader();
            var id = new BlobContentId(reader.DebugMetadataHeader!.Id);
            var debug = pe.ReadDebugDirectory().Single(e => e.Type == DebugDirectoryEntryType.CodeView);
            var code = pe.ReadCodeViewDebugDirectoryData(debug);
            Assert.Equal(id.Guid, code.Guid); Assert.Equal(id.Stamp, debug.Stamp); Assert.Equal(1, code.Age);
            var slot = runtime["slot"]!.GetValue<string>()[..^4];
            var proof = Assert.Single(before, p => p!["Slot"]!.GetValue<string>() == slot)!;
            Assert.Equal(runtime["sha256"]!.GetValue<string>(), proof["DllSha256"]!.GetValue<string>());
            Assert.Equal(code.Guid.ToString(), proof["CodeViewGuid"]!.GetValue<string>());
            Assert.Equal(debug.Stamp, proof["CodeViewStamp"]!.GetValue<uint>());
            Assert.Equal(reader.Documents.Count, proof["Documents"]!.AsArray().Count);
            foreach (var handle in reader.Documents)
            {
                var document = reader.GetDocument(handle);
                var name = reader.GetString(document.Name).Replace('\\', '/');
                var saved = Assert.Single(proof["Documents"]!.AsArray(), p =>
                    p!["Name"]!.GetValue<string>() == name)!;
                var checksum = reader.GetBlobBytes(document.Hash);
                Assert.Equal(Convert.ToHexStringLower(checksum), saved["Checksum"]!.GetValue<string>());
                if (saved["Source"] is null)
                {
                    Assert.True(slot is "loaded-oracle" or "raw-oracle" && name.Contains("/obj/"));
                    Assert.Equal("frozen-generated-document-not-in-original-source-export",
                        saved["Availability"]!.GetValue<string>());
                    continue;
                }
                var source = saved["Source"]!.GetValue<string>();
                Assert.True(saved["InInputIdentity"]!.GetValue<bool>());
                var bytes = File.ReadAllBytes(Path.Combine(DirectoryPath, "inputs", source));
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(DirectoryPath,
                    "observations/runtime-sources", slot, source)));
                var algorithm = reader.GetGuid(document.HashAlgorithm);
                Assert.Equal(algorithm.ToString(), saved["Algorithm"]!.GetValue<string>());
                Assert.True(algorithm == new Guid("8829d00f-11b8-4213-878b-770e8597ac16")
                    || algorithm == new Guid("ff1816ec-aa5e-4d10-87f7-6f4963833460"));
                Assert.Equal(checksum, algorithm == new Guid("8829d00f-11b8-4213-878b-770e8597ac16")
                    ? System.Security.Cryptography.SHA256.HashData(bytes)
                    : System.Security.Cryptography.SHA1.HashData(bytes));
            }
            if (runtime["slot"]!.GetValue<string>() != "capture.dll") continue;
            var docs = reader.Documents.Select(handle => reader.GetDocument(handle)).Select(document => new
            {
                Name = reader.GetString(document.Name).Replace('\\', '/'),
                Algorithm = reader.GetGuid(document.HashAlgorithm), Checksum = reader.GetBlobBytes(document.Hash),
            }).ToArray();
            var sourceEntries = manifest["identity"]!["inputs"]!.AsArray().Where(e =>
                e!["path"]!.GetValue<string>().EndsWith(".cs", StringComparison.Ordinal)
                && (e["role"]!.GetValue<string>() == "auxiliary"
                    || e["path"]!.GetValue<string>().Contains("MixedTailReference/Capture/", StringComparison.Ordinal)
                    || e["path"]!.GetValue<string>() == "docs/requests/T168/Program.cs"));
            foreach (var source in sourceEntries)
            {
                var path = source!["path"]!.GetValue<string>();
                var doc = Assert.Single(docs, d => d.Name.EndsWith("/" + path, StringComparison.Ordinal));
                Assert.Equal(new Guid("8829d00f-11b8-4213-878b-770e8597ac16"), doc.Algorithm);
                Assert.Equal(source["sha256"]!.GetValue<string>(), Convert.ToHexStringLower(doc.Checksum));
            }
        }
    }

    internal static void RuntimeFile(string path, JsonNode identity)
    {
        Assert.Equal(identity["bytes"]!.GetValue<long>(), new FileInfo(path).Length);
        Assert.Equal(identity["sha256"]!.GetValue<string>(), MixedTailRuntime.Hash(path));
    }
}
