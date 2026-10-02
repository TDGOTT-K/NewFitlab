using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Dogma.Import;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Dogma.Fixtures;

public sealed class NativeFrozenGraphTests
{
    private const string FrozenCommit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8";
    private const string ArchiveHash = "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2";

    [Fact]
    public void FixedNativeExportsExistAndEveryRequestedRootMatchesFrozenEvaluatorBits()
    {
        var directory = FixtureDirectory();
        var manifestPath = Path.Combine(directory, "native-graphs.json");
        Assert.True(File.Exists(manifestPath), "Missing real frozen graph manifest: " + manifestPath);
        using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var input = manifest.RootElement;
        Assert.Equal(1, input.GetProperty("schema").GetInt32());
        Assert.Equal(FrozenCommit, input.GetProperty("sourceCommit").GetString());
        Assert.Equal("native", input.GetProperty("verification").GetString());
        Assert.Equal(3503375, input.GetProperty("buildNumber").GetInt32());
        Assert.Equal(ArchiveHash, input.GetProperty("originalOfficialArchiveSha256").GetString());
        var sources = input.GetProperty("sources");
        Assert.True(sources.GetArrayLength() > 0, "Frozen export input hashes must be recorded.");
        foreach (var source in sources.EnumerateArray())
        {
            Assert.StartsWith("tests/fixtures/", source.GetProperty("path").GetString());
            Assert.Matches("^[0-9a-f]{64}$", source.GetProperty("sha256").GetString());
            Assert.Matches("^[0-9a-f]{40}$", source.GetProperty("gitBlob").GetString());
            Assert.True(source.GetProperty("bytes").GetInt32() > 0);
        }
        var cases = input.GetProperty("cases");
        Assert.InRange(cases.GetArrayLength(), 1, 6);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fixture in cases.EnumerateArray())
        {
            var id = fixture.GetProperty("id").GetString()!;
            Assert.True(ids.Add(id), "Duplicate native fixture identity: " + id);
            Assert.False(string.IsNullOrWhiteSpace(fixture.GetProperty("scope").GetString()));
            var filename = fixture.GetProperty("snapshot").GetString()!;
            Assert.Equal(filename, Path.GetFileName(filename));
            Assert.EndsWith(".snapshot.json", filename);
            var path = Path.Combine(directory, filename);
            Assert.Equal(fixture.GetProperty("snapshotSha256").GetString(),
                Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))));
            var snapshot = Wire.Read<EveFittingGraphSnapshot>(path);
            Assert.Equal(3503375, snapshot.Source.BuildNumber);
            // The old helper imports a derived subset ZIP. Its hash is distinct from the official full archive.
            var subsetHash = fixture.GetProperty("subsetArchiveSha256").GetString();
            Assert.Matches("^[0-9a-f]{64}$", subsetHash);
            Assert.NotEqual(ArchiveHash, subsetHash);
            Assert.Equal(subsetHash, snapshot.Source.ArchiveSha256);
            Assert.Equal(fixture.GetProperty("indexSha256").GetString(), snapshot.Source.IndexSha256);
            Assert.Equal(EveFitting.RuleVersion, snapshot.Source.RuleVersion);
            var request = Wire.Read<EveFitRequest>(Path.Combine(directory, id + ".request.json"));
            Assert.Equal(fixture.GetProperty("inputHash").GetString(), Wire.Hash(request));
            Assert.Equal(Wire.Hash(request), snapshot.FitHash);
            Compare(snapshot);
        }
    }

    private static void Compare(EveFittingGraphSnapshot snapshot)
    {
        // This reproduces all frozen baseline reads and validates graph/trace consistency before comparison.
        var reference = snapshot.EvaluateBase(snapshot.Source);
        Assert.NotEmpty(snapshot.EvaluationKeys);
        var roots = new AttributeKey[snapshot.EvaluationKeys.Count];
        for (var i = 0; i < roots.Length; i++)
        {
            var key = snapshot.EvaluationKeys[i];
            var slash = key.LastIndexOf('/');
            roots[i] = new(key[..slash], int.Parse(key[(slash + 1)..], CultureInfo.InvariantCulture));
        }
        var result = DogmaProgramCompiler.Compile(FrozenGraphAdapter.Read(Wire.Encode(snapshot.Graph)), roots);
        Assert.True(result.Compiled, result.ToString());
        var compiled = result.Value!;
        var actual = compiled.CreateState();
        Assert.Equal(roots.Length, compiled.RootCount);
        for (var i = 0; i < roots.Length; i++)
        {
            Assert.Equal(roots[i], compiled.RootKey(i));
            Assert.Equal(AttributeFault.None, actual.FaultOf(compiled.RootSlot(i)));
            Assert.Equal(BitConverter.DoubleToInt64Bits(reference[snapshot.EvaluationKeys[i]].Value),
                BitConverter.DoubleToInt64Bits(actual.Get(compiled.RootSlot(i))));
        }
        Assert.Equal(-1, compiled.FirstFaultedRoot(actual));
    }

    private static string FixtureDirectory()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))
            && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent!;
        return Path.Combine(root.FullName, "tests", "NEngine.Integration.Tests", "Dogma", "Fixtures");
    }
}
