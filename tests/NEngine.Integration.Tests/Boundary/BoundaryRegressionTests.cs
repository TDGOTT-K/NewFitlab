using System.Text.Json;
using NEngine.Testing;
using Xunit;

namespace NEngine.Integration.Tests.Boundary;

public sealed class BoundaryRegressionTests
{
    [Theory]
    [InlineData("paid-effect-renewal")]
    [InlineData("paid-effect-renewal-no-ammo")]
    [InlineData("renewal-warp-entry")]
    [InlineData("two-team-decisions")]
    [InlineData("aoe-missile-arrival")]
    [InlineData("bomb-fuse-aoe")]
    [InlineData("mutual-lethal-tail")]
    public void Fresh_oracle_matches_committed_reference_records(string fixture)
    {
        var root = BoundaryFiles.Root();
        var directory = Path.Combine(root, "tests", "fixtures", "boundary");
        var inputPath = Path.Combine(directory, fixture + ".input.json");
        var expectedPath = Path.Combine(directory, fixture + ".oracle.json");
        var input = BoundaryFiles.Read<BoundaryInput>(inputPath);
        var golden = BoundaryFiles.Read<BoundaryGolden>(expectedPath);
        Assert.Equal(fixture, input.Id);
        Assert.Equal(fixture, golden.Fixture);
        Assert.Equal("d45e7547f6daba2a9d94707ac30d85b2e60b59c8", golden.SourceCommit);
        Assert.Equal(BoundarySourceContractTests.Sha256(inputPath), golden.InputSha256);
        Assert.Matches("^[0-9a-f]{64}$", golden.OracleDllSha256);
        Assert.Equal(input.BoundariesUs, golden.Boundaries.Select(b => b.TimeUs).ToArray());
        AssertFixtureBinding(root, fixture, inputPath, expectedPath, golden);
        AssertOracleProvenance(root);
        // One side reads a fixed record; the other executes a fresh frozen engine. No capture here.
        var receipt = DifferentialRun.Compare(fixture, golden.SourceCommit, new SavedBoundaryAdapter(golden.Boundaries),
            new OracleBoundaryAdapter(input), input.BoundariesUs, TimeSpan.FromSeconds(10), maxBoundaries: 3);
        Assert.True(receipt.Difference.Equal, string.Join("\n", receipt.Difference.Details));
        Assert.Null(receipt.FirstFailedBoundary);
        Assert.Equal(input.BoundariesUs.Length, receipt.ComparedBoundaries);
    }

    private static void AssertFixtureBinding(string root, string fixture, string inputPath, string expectedPath,
        BoundaryGolden golden)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "boundary", "manifest.json")));
        var document = manifest.RootElement;
        Assert.Equal("reference_record_regression", document.GetProperty("comparisonKind").GetString());
        Assert.False(document.GetProperty("newEveEquivalence").GetBoolean());
        Assert.False(document.GetProperty("runtimeRegistrationEnabled").GetBoolean());
        Assert.Equal(golden.SourceCommit, document.GetProperty("sourceCommit").GetString());
        Assert.Contains(golden.OracleDllSha256,
            document.GetProperty("captureOracleDllSha256s").EnumerateArray().Select(v => v.GetString()));
        var entry = Assert.Single(document.GetProperty("fixtures").EnumerateArray(),
            f => f.GetProperty("id").GetString() == fixture);
        Assert.Equal(golden.OracleDllSha256, entry.GetProperty("captureOracleDllSha256").GetString());
        Assert.Equal(inputPath, Path.GetFullPath(Path.Combine(root, entry.GetProperty("input").GetString()!)));
        Assert.Equal(expectedPath, Path.GetFullPath(Path.Combine(root, entry.GetProperty("expected").GetString()!)));
        Assert.Equal(golden.InputSha256, entry.GetProperty("inputSha256").GetString());
        Assert.Equal(BoundarySourceContractTests.Sha256(expectedPath), entry.GetProperty("expectedSha256").GetString());
        Assert.Equal(golden.Boundaries.Select(b => b.TimeUs).ToArray(),
            entry.GetProperty("boundariesUs").EnumerateArray().Select(b => b.GetInt64()).ToArray());
        foreach (var collection in entry.GetProperty("requiredProjection").EnumerateArray())
            Assert.All(golden.Boundaries, b => Assert.Contains(collection.GetString()!, b.Collections.Keys));
    }

    private static void AssertOracleProvenance(string root)
    {
        var raw = Path.Combine(root, "oracle", "raw");
        using var provenance = JsonDocument.Parse(File.ReadAllText(Path.Combine(raw, "ORACLE.json")));
        var document = provenance.RootElement;
        Assert.Equal("d45e7547f6daba2a9d94707ac30d85b2e60b59c8", document.GetProperty("commit").GetString());
        Assert.Equal("10.0.401", document.GetProperty("sdk").GetString());
        Assert.False(document.GetProperty("detMathPatched").GetBoolean());
        var dll = Path.Combine(raw, "bin", "NEngine.Core.dll");
        var hash = BoundarySourceContractTests.Sha256(dll);
        Assert.Equal(hash, document.GetProperty("outputs").GetProperty("bin/NEngine.Core.dll").GetString());
        Assert.Equal(hash, BoundarySourceContractTests.Sha256(typeof(NEngine.Core.Simulation).Assembly.Location));
        using var manifest = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "boundary", "manifest.json")));
        foreach (var source in manifest.RootElement.GetProperty("sourceFiles").EnumerateArray())
        {
            var path = source.GetProperty("path").GetString()!;
            var sourceHash = BoundarySourceContractTests.Sha256(Path.Combine(root, path));
            Assert.Equal(source.GetProperty("sha256").GetString(), sourceHash);
            Assert.Equal(sourceHash, document.GetProperty("source_files")
                .GetProperty(path["oracle/raw/".Length..]).GetString());
        }
    }
}
