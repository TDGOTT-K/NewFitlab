using System.Reflection.Metadata;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

internal static class MissileFlightPdb
{
    internal static object Bind(string assembly, string role, IEnumerable<string> paths)
    {
        using var stream = File.OpenRead(Path.ChangeExtension(assembly, ".pdb"));
        using var provider = MetadataReaderProvider.FromPortablePdbStream(stream);
        var reader = provider.GetMetadataReader();
        var documents = reader.Documents.Select(handle =>
        {
            var document = reader.GetDocument(handle);
            var path = reader.GetString(document.Name);
            return new
            {
                Path = Path.GetRelativePath(StaticDataFixture.Root, path).Replace('\\', '/'),
                HashAlgorithm = reader.GetGuid(document.HashAlgorithm),
                DocumentChecksum = Convert.ToHexStringLower(reader.GetBlobBytes(document.Hash)),
            };
        }).ToArray();
        return paths.Where(p => p.EndsWith(".cs", StringComparison.Ordinal)).Select(path =>
        {
            var document = Assert.Single(documents, d => d.Path == path);
            Assert.Equal(new Guid("8829d00f-11b8-4213-878b-770e8597ac16"), document.HashAlgorithm);
            var hash = WeaponCapture.Hash(Path.Combine(StaticDataFixture.Root, path));
            Assert.Equal(hash, document.DocumentChecksum);
            return new { AssemblyRole = role, document.Path, document.HashAlgorithm,
                document.DocumentChecksum, SourceSha256 = hash };
        }).ToArray();
    }
}
