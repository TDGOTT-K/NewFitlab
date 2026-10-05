using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

internal static class MissileFlightHistoricalPdb
{
    internal static void CheckPair(string assembly, string pdb)
    {
        using var peStream = File.OpenRead(assembly);
        using var pe = new PEReader(peStream);
        var entry = Assert.Single(pe.ReadDebugDirectory(), e => e.Type == DebugDirectoryEntryType.CodeView);
        var codeView = pe.ReadCodeViewDebugDirectoryData(entry);
        using var pdbStream = File.OpenRead(pdb);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(pdbStream);
        var reader = provider.GetMetadataReader();
        var id = new BlobContentId(reader.DebugMetadataHeader!.Id);
        Assert.Equal(id.Guid, codeView.Guid);
        Assert.Equal(id.Stamp, entry.Stamp);
        Assert.Equal(1, codeView.Age);
    }

    internal static void CheckDocuments(string pdb, string role, string capturedRoot,
        JsonArray expected, JsonArray sources)
    {
        using var stream = File.OpenRead(pdb);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(stream);
        var reader = provider.GetMetadataReader();
        var paths = sources.Where(s => Text(s!, "Path").EndsWith(".cs", StringComparison.Ordinal))
            .Select(s => Text(s!, "Path")).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(paths, expected.Select(d => Text(d!, "Path")).Order(StringComparer.Ordinal));
        foreach (var document in expected)
        {
            var path = Text(document!, "Path");
            var handle = Assert.Single(reader.Documents, handle =>
                reader.GetString(reader.GetDocument(handle).Name).Replace('\\', '/') == capturedRoot + "/" + path);
            var actual = reader.GetDocument(handle);
            Assert.Equal(role, Text(document!, "AssemblyRole"));
            Assert.Equal(new Guid("8829d00f-11b8-4213-878b-770e8597ac16"),
                reader.GetGuid(actual.HashAlgorithm));
            Assert.Equal(reader.GetGuid(actual.HashAlgorithm).ToString(), Text(document!, "HashAlgorithm"));
            var checksum = Convert.ToHexStringLower(reader.GetBlobBytes(actual.Hash));
            Assert.Equal(checksum, Text(document!, "DocumentChecksum"));
            Assert.Equal(checksum, Text(document!, "SourceSha256"));
            var source = Assert.Single(sources, s => Text(s!, "Path") == path)!;
            Assert.Equal(Text(source, "Sha256"), checksum);
            Assert.Equal(WeaponCapture.Hash(MissileFlightHistoricalIdentity.SourcePath(path)), checksum);
        }
    }

    private static string Text(JsonNode node, string field) => node[field]!.GetValue<string>();
}
