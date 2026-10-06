using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

internal sealed record WarpSourceSharedFile(string File, string Sha256, int Bytes);

// Immutable bytes are shared by complete content, independently of request labels and live case objects.
internal static class WarpSourceStorage
{
    private static readonly ConcurrentDictionary<string, Lazy<string>> Written = new();
    internal static string Root => Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime/shared");

    internal static WarpSourceSharedFile Identity(byte[] bytes)
    {
        var hash = StaticDataFixture.Hash(bytes);
        return new("../shared/blobs/" + hash + ".bin", hash, bytes.Length);
    }

    internal static void Persist(WarpSourceSharedFile identity, byte[] bytes)
    {
        Assert.Equal(identity.Bytes, bytes.Length); Assert.Equal(identity.Sha256, StaticDataFixture.Hash(bytes));
        var path = Path.Combine(Root, "blobs", identity.Sha256 + ".bin");
        var written = Written.GetOrAdd(identity.Sha256, _ => new Lazy<string>(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (!File.Exists(path)) WarpSourceBudget.Write(path, bytes);
            Assert.Equal(identity.Bytes, new FileInfo(path).Length);
            Assert.Equal(identity.Sha256, StaticDataFixture.Hash(File.ReadAllBytes(path)));
            return path;
        })).Value;
        Assert.Equal(path, written);
    }

    internal static string SealedContentKey(StaticDataFixture files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(byte[] bytes)
        {
            hash.AppendData(BitConverter.GetBytes(bytes.Length)); hash.AppendData(bytes);
        }
        Add(files.ManifestBytes);
        hash.AppendData(BitConverter.GetBytes(files.Content.Count));
        foreach (var (path, bytes) in files.Content.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            Add(Encoding.UTF8.GetBytes(path)); Add(bytes);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
