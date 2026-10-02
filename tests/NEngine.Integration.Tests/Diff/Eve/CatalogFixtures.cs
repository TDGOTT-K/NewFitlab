using System.Security.Cryptography;
using System.Text.Json;
using NEngine.Integration.Tests.Boundary;
using NEngine.Testing;
using Xunit;

namespace NEngine.Integration.Tests.Diff.Eve;

internal sealed record CatalogSource(string Path, string Sha256);
internal sealed record CatalogField(string Name, string Kind, string Source);
internal sealed record CatalogProjection(string Name, string Order, string IdentitySource, CatalogField[] Fields);
internal sealed record CatalogFixture(string Id, string ComparisonKind, string Input, string InputSha256,
    string? Expected, string? ExpectedSha256, long[] BoundariesUs, int TimeoutSeconds, int MaxBoundaries,
    long? Seed, string ProjectionSchema, string[] Mechanisms, string[] RequiredProjection,
    string? HitAssertion, string[] Limits);
internal sealed record NestedMutation(string Collection, string Field, string Fixture, long TimeUs,
    string[] LeafPath, string Encoding);
internal sealed record FixtureCatalog(int Schema, int FixtureLimit, string SourceCommit, string Sdk,
    bool DetMathPatched, bool RuntimeRegistrationEnabled, CatalogSource[] Sources,
    CatalogProjection[] Projections, CatalogFixture[] Fixtures, NestedMutation[] NestedMutations,
    JsonElement BoundarySource, JsonElement NewEveEquivalence, JsonElement PerformanceCandidates);
internal sealed record FreshSnapshot(string Fixture, BoundarySnapshot Value);

internal static class CatalogFixtures
{
    internal const string FrozenCommit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8";
    internal static FixtureCatalog Read() => BoundaryFiles.Read<FixtureCatalog>(Path.Combine(
        BoundaryFiles.Root(), "tests", "fixtures", "catalog", "manifest.json"));
    internal static string PathInRoot(string path) => Path.Combine(BoundaryFiles.Root(), path);
    internal static string Sha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    internal static List<FreshSnapshot> CaptureFresh(FixtureCatalog catalog)
    {
        var result = new List<FreshSnapshot>();
        foreach (var fixture in catalog.Fixtures.Where(f => f.ComparisonKind == "reference_record_regression"))
        {
            var input = BoundaryFiles.Read<BoundaryInput>(PathInRoot(fixture.Input));
            var golden = BoundaryFiles.Read<BoundaryGolden>(PathInRoot(fixture.Expected!));
            var fresh = new RecordingOracle(input, result);
            var receipt = DifferentialRun.Compare(fixture.Id, catalog.SourceCommit,
                new SavedBoundaryAdapter(golden.Boundaries), fresh, fixture.BoundariesUs,
                TimeSpan.FromSeconds(fixture.TimeoutSeconds), fixture.MaxBoundaries);
            Assert.True(receipt.Difference.Equal, string.Join("\n", receipt.Difference.Details));
            Assert.Equal(fixture.BoundariesUs.Length, receipt.ComparedBoundaries);
            Assert.Null(receipt.FirstFailedBoundary);
        }
        Assert.Equal(15, result.Count);
        return result;
    }

    private sealed class RecordingOracle(BoundaryInput input, List<FreshSnapshot> output) : IBoundaryAdapter
    {
        private readonly OracleBoundaryAdapter oracle = new(input);
        public BoundaryProjection AdvanceAndProject(long timeUs)
        {
            var snapshot = oracle.Advance(timeUs);
            output.Add(new(input.Id, snapshot));
            return snapshot.Project();
        }
    }
}
