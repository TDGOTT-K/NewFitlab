using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference.Consumer;

internal static class ApprovedBayHistory
{
    internal static void Verify(string root, JsonObject manifest)
    {
        var before = ApprovedBayBundle.Read("observations/runtime-before.json", root);
        var after = ApprovedBayBundle.Read("observations/runtime-after.json", root);
        ApprovedBayJson.Equal(before["Pairs"], after["Pairs"], "historical-original-seven-pairs");
        var pairs = before["Pairs"]!.AsArray(); Assert.Equal(7, pairs.Count);
        foreach (var entry in manifest["identity"]!["runtime"]!.AsArray())
        {
            var slot = entry!["slot"]!.GetValue<string>();
            if (!slot.EndsWith(".dll", StringComparison.Ordinal)) continue;
            var path = entry["path"]!.GetValue<string>();
            var proof = Assert.Single(pairs, p => p!["Slot"]!.GetValue<string>() == slot[..^4])!;
            Assert.Equal(path, proof["Dll"]!.GetValue<string>());
            Assert.Equal(entry["sha256"]!.GetValue<string>(), proof["DllSha256"]!.GetValue<string>());
            var pdb = Assert.Single(manifest["identity"]!["runtime"]!.AsArray(),
                p => p!["slot"]!.GetValue<string>() == slot[..^4] + ".pdb")!;
            Assert.Equal(pdb["sha256"]!.GetValue<string>(), proof["PdbSha256"]!.GetValue<string>());
            var dll = Path.Combine(root, "runtime", path);
            var pdbPath = Path.Combine(root, "runtime", pdb["path"]!.GetValue<string>());
            Pair(dll, pdbPath, proof, root, manifest);
        }
        foreach (var extension in new[] { ".dll", ".pdb" })
        {
            var entries = manifest["identity"]!["runtime"]!.AsArray();
            Assert.Equal(Assert.Single(entries, p => p!["slot"]!.GetValue<string>() == "raw-oracle" + extension)!
                    ["sha256"]!.GetValue<string>(),
                Assert.Single(entries, p => p!["slot"]!.GetValue<string>() == "loaded-oracle" + extension)!
                    ["sha256"]!.GetValue<string>());
        }
        foreach (var runtime in new[] { before, after })
        {
            Assert.Contains(".NET 10.", runtime["Framework"]!.GetValue<string>());
            var assertion = runtime["AssertionAssembly"]!;
            Assert.Contains("xunit.v3.assert", assertion["FullName"]!.GetValue<string>());
            Assert.False(assertion["Framework"]!.GetValue<bool>());
            var entries = manifest["identity"]!["inputs"]!.AsArray()
                .Concat(manifest["identity"]!["runtime"]!.AsArray()).ToArray();
            foreach (var loaded in runtime["LoadedAssemblies"]!.AsArray())
            {
                Assert.NotEmpty(loaded!["Location"]!.GetValue<string>());
                Assert.Equal(64, loaded["Sha256"]!.GetValue<string>().Length);
                if (loaded["Framework"]!.GetValue<bool>()) continue;
                var location = loaded["Location"]!.GetValue<string>().Replace('\\', '/');
                Assert.Contains(entries, e => location.EndsWith("/" + e!["path"]!.GetValue<string>(),
                    StringComparison.OrdinalIgnoreCase)
                    && loaded["Sha256"]!.GetValue<string>() == e["sha256"]!.GetValue<string>());
            }
            Assert.Empty(runtime["NativeAssets"]!.AsArray());
            Assert.Equal(64, runtime["Environment"]!["ProcessPathSha256"]!.GetValue<string>().Length);
        }
    }

    internal static void PairIdentity(string dll, string pdb)
    {
        using var binary = File.OpenRead(dll); using var pe = new PEReader(binary);
        using var symbols = File.OpenRead(pdb);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(symbols);
        var reader = provider.GetMetadataReader(); var id = new BlobContentId(reader.DebugMetadataHeader!.Id);
        var debug = Assert.Single(pe.ReadDebugDirectory(), d => d.Type == DebugDirectoryEntryType.CodeView);
        var code = pe.ReadCodeViewDebugDirectoryData(debug);
        Assert.Equal(id.Guid, code.Guid); Assert.Equal(id.Stamp, debug.Stamp); Assert.Equal(1, code.Age);
    }

    private static void Pair(string dll, string pdb, JsonNode proof, string root, JsonObject manifest)
    {
        PairIdentity(dll, pdb);
        using var binary = File.OpenRead(dll); using var pe = new PEReader(binary);
        using var symbols = File.OpenRead(pdb);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(symbols);
        var reader = provider.GetMetadataReader(); var id = new BlobContentId(reader.DebugMetadataHeader!.Id);
        Assert.Equal(id.Guid.ToString(), proof["PortablePdbGuid"]!.GetValue<string>());
        Assert.Equal(id.Stamp, proof["PortablePdbStamp"]!.GetValue<uint>());
        Assert.Equal(id.Guid.ToString(), proof["CodeViewGuid"]!.GetValue<string>());
        Assert.Equal(id.Stamp, proof["CodeViewStamp"]!.GetValue<uint>());
        Assert.Equal(reader.Documents.Count, proof["Documents"]!.AsArray().Count);
        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var handle in reader.Documents)
        {
            var document = reader.GetDocument(handle); var name = reader.GetString(document.Name).Replace('\\', '/');
            var saved = Assert.Single(proof["Documents"]!.AsArray(), d => d!["Name"]!.GetValue<string>() == name)!;
            var algorithm = reader.GetGuid(document.HashAlgorithm);
            Assert.Equal(algorithm.ToString(), saved["Algorithm"]!.GetValue<string>());
            var checksum = reader.GetBlobBytes(document.Hash);
            Assert.Equal(Convert.ToHexStringLower(checksum), saved["Checksum"]!.GetValue<string>());
            var bytes = File.ReadAllBytes(Path.Combine(root, "observations/before",
                saved["SavedPath"]!.GetValue<string>()));
            Assert.Equal(bytes.Length, saved["Bytes"]!.GetValue<int>());
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), saved["Sha256"]!.GetValue<string>());
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(root, "observations/after",
                saved["SavedPath"]!.GetValue<string>())));
            var sha256 = new Guid("8829d00f-11b8-4213-878b-770e8597ac16");
            Assert.True(algorithm == sha256 || algorithm == new Guid("ff1816ec-aa5e-4d10-87f7-6f4963833460"));
            Assert.Equal(checksum, algorithm == sha256 ? SHA256.HashData(bytes) : SHA1.HashData(bytes));
            if (saved["Source"] is { } source)
            {
                var relative = source.GetValue<string>(); matched.Add(relative);
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(root, "inputs", relative)));
            }
            if (saved["Embedded"]!.GetValue<bool>()) Assert.Equal(bytes, Embedded(reader, handle));
            else Assert.NotNull(saved["Source"]);
        }
        if (proof["Slot"]!.GetValue<string>() != "capture") return;
        var required = manifest["identity"]!["inputs"]!.AsArray().Select(p => p!["path"]!.GetValue<string>())
            .Where(p => p.EndsWith(".cs", StringComparison.Ordinal)
                && (p.Contains("EmptyDroneBayReference/Capture/", StringComparison.Ordinal)
                    || p == "docs/requests/T174/Program.cs"
                    || p.EndsWith("/StaticDataFixture.cs", StringComparison.Ordinal)
                    || p.EndsWith("/InstanceFixture.cs", StringComparison.Ordinal))).ToArray();
        Assert.NotEmpty(required); Assert.All(required, p => Assert.Contains(p, matched));
    }

    private static byte[] Embedded(MetadataReader reader, DocumentHandle handle)
    {
        var entries = reader.GetCustomDebugInformation(handle).Select(reader.GetCustomDebugInformation)
            .Where(e => reader.GetGuid(e.Kind) == new Guid("0e8a571b-6926-466e-b4ad-8ab04611f5fe"));
        var blob = reader.GetBlobBytes(Assert.Single(entries).Value);
        var length = BitConverter.ToInt32(blob, 0);
        if (length == 0) return blob[4..];
        using var stream = new MemoryStream(blob, 4, blob.Length - 4);
        using var deflate = new DeflateStream(stream, CompressionMode.Decompress);
        using var output = new MemoryStream(); deflate.CopyTo(output);
        var bytes = output.ToArray(); Assert.Equal(length, bytes.Length); return bytes;
    }
}
