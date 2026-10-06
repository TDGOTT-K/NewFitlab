using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal static class BayPdb
{
    internal static object Proof(string root, string dll, string slot, JsonObject identity, string output)
    {
        var pdb = Path.ChangeExtension(dll, ".pdb");
        using var peStream = File.OpenRead(dll);
        using var pe = new PEReader(peStream);
        using var pdbStream = File.OpenRead(pdb);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(pdbStream);
        var reader = provider.GetMetadataReader();
        var content = new BlobContentId(reader.DebugMetadataHeader!.Id);
        var debug = pe.ReadDebugDirectory().Single(e => e.Type == DebugDirectoryEntryType.CodeView);
        var code = pe.ReadCodeViewDebugDirectoryData(debug);
        Assert.Equal(content.Guid, code.Guid); Assert.Equal(content.Stamp, debug.Stamp); Assert.Equal(1, code.Age);
        var sources = identity["inputs"]!.AsArray().Select(e => e!["path"]!.GetValue<string>())
            .Where(p => p.EndsWith(".cs", StringComparison.Ordinal)).ToArray();
        var required = slot == "capture" ? sources.Where(p =>
            p.Contains("EmptyDroneBayReference/Capture/", StringComparison.Ordinal)
            || p == "docs/requests/T174/Program.cs"
            || p.EndsWith("/StaticDataFixture.cs", StringComparison.Ordinal)
            || p.EndsWith("/InstanceFixture.cs", StringComparison.Ordinal)).ToArray() : [];
        var matched = new HashSet<string>(StringComparer.Ordinal);
        var documents = new List<object>();
        foreach (var handle in reader.Documents)
        {
            var document = reader.GetDocument(handle);
            var name = reader.GetString(document.Name).Replace('\\', '/');
            var algorithm = reader.GetGuid(document.HashAlgorithm);
            var checksum = reader.GetBlobBytes(document.Hash);
            var source = Source(root, name, sources);
            var embedded = Embedded(reader, handle);
            Assert.True(source is not null || embedded is not null, "PDB source unavailable: " + name);
            var bytes = source is null ? embedded! : File.ReadAllBytes(Path.Combine(root, source));
            if (embedded is not null) Assert.Equal(bytes, embedded);
            var sha256 = new Guid("8829d00f-11b8-4213-878b-770e8597ac16");
            var sha1 = new Guid("ff1816ec-aa5e-4d10-87f7-6f4963833460");
            Assert.True(algorithm == sha256 || algorithm == sha1);
            Assert.Equal(checksum, algorithm == sha256 ? SHA256.HashData(bytes) : SHA1.HashData(bytes));
            if (source is not null) matched.Add(source);
            var relative = source ?? "embedded/" + Convert.ToHexStringLower(SHA256.HashData(bytes))
                + "/" + Path.GetFileName(name);
            var saved = Path.Combine(output, "runtime-sources", slot, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
            File.WriteAllBytes(saved, bytes);
            documents.Add(new
            {
                Name = name, Source = source, Embedded = embedded is not null, Algorithm = algorithm,
                Checksum = Convert.ToHexStringLower(checksum), Bytes = bytes.Length,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                SavedPath = Path.GetRelativePath(output, saved).Replace('\\', '/'),
            });
        }
        Assert.All(required, path => Assert.Contains(path, matched));
        return new
        {
            Slot = slot, Dll = Path.GetRelativePath(root, dll).Replace('\\', '/'), DllSha256 = BayRuntime.Hash(dll),
            Pdb = Path.GetRelativePath(root, pdb).Replace('\\', '/'), PdbSha256 = BayRuntime.Hash(pdb),
            CodeViewGuid = code.Guid, CodeViewStamp = debug.Stamp, code.Age,
            PortablePdbGuid = content.Guid, PortablePdbStamp = content.Stamp, Documents = documents,
        };
    }

    private static byte[]? Embedded(MetadataReader reader, DocumentHandle handle)
    {
        var kind = new Guid("0e8a571b-6926-466e-b4ad-8ab04611f5fe");
        var entries = reader.GetCustomDebugInformation(handle).Select(reader.GetCustomDebugInformation)
            .Where(e => reader.GetGuid(e.Kind) == kind).ToArray();
        if (entries.Length == 0) return null;
        var entry = Assert.Single(entries);
        var blob = reader.GetBlobBytes(entry.Value);
        var length = BitConverter.ToInt32(blob, 0);
        if (length == 0) return blob[4..];
        using var source = new MemoryStream(blob, 4, blob.Length - 4);
        using var deflate = new DeflateStream(source, CompressionMode.Decompress);
        using var target = new MemoryStream();
        deflate.CopyTo(target);
        var bytes = target.ToArray();
        Assert.Equal(length, bytes.Length);
        return bytes;
    }

    private static string? Source(string root, string name, string[] sources)
    {
        var full = Path.GetFullPath(name);
        var prefix = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
        if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            var relative = Path.GetRelativePath(root, full).Replace('\\', '/');
            if (sources.Contains(relative, StringComparer.Ordinal) && File.Exists(full)) return relative;
        }
        var matches = sources.Where(p => name.EndsWith("/" + p, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length == 1) return matches[0];
        const string marker = "/src/NEngine.Core/";
        var index = name.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        var path = index < 0 ? null : "oracle/raw/src/src/NEngine.Core/" + name[(index + marker.Length)..];
        return path is not null && sources.Contains(path, StringComparer.Ordinal) ? path : null;
    }
}
