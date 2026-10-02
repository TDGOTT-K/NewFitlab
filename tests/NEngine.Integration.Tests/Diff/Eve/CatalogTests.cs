using System.Text.Json;
using NEngine.Integration.Tests.Boundary;
using NEngine.Testing;
using Xunit;

namespace NEngine.Integration.Tests.Diff.Eve;

public sealed class CatalogTests
{
    [Fact]
    public void Eight_cases_bind_fixed_sources_and_separate_comparison_claims()
    {
        var catalog = CatalogFixtures.Read();
        Assert.Equal(1, catalog.Schema);
        Assert.Equal(20, catalog.FixtureLimit);
        Assert.Equal(8, catalog.Fixtures.Length);
        Assert.Equal(8, catalog.Fixtures.Select(f => f.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(CatalogFixtures.FrozenCommit, catalog.SourceCommit);
        Assert.Equal("10.0.401", catalog.Sdk);
        Assert.False(catalog.DetMathPatched);
        Assert.False(catalog.RuntimeRegistrationEnabled);
        Assert.Equal("blocked", catalog.NewEveEquivalence.GetProperty("status").GetString());
        Assert.Equal("T110", catalog.NewEveEquivalence.GetProperty("task").GetString());
        Assert.False(catalog.NewEveEquivalence.GetProperty("verified").GetBoolean());
        Assert.Equal("c9b6dd23c5a406bb859b4c55861f09d098927d61",
            catalog.BoundarySource.GetProperty("acceptedCommit").GetString());
        var boundaryManifest = catalog.BoundarySource.GetProperty("manifest").GetString()!;
        Assert.Equal("tests/fixtures/boundary/manifest.json", boundaryManifest);
        Assert.Equal(catalog.BoundarySource.GetProperty("manifestSha256").GetString(),
            CatalogFixtures.Sha256(CatalogFixtures.PathInRoot(boundaryManifest)));
        Assert.Equal(7, catalog.BoundarySource.GetProperty("referenceFixtureCount").GetInt32());
        Assert.Equal(15, catalog.BoundarySource.GetProperty("referenceBoundaryCount").GetInt32());
        foreach (var source in catalog.Sources)
            Assert.Equal(source.Sha256, CatalogFixtures.Sha256(CatalogFixtures.PathInRoot(source.Path)));
        Assert.Equal(15, catalog.Projections.Length);
        Assert.Equal(15, catalog.Projections.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.All(catalog.Projections, projection =>
        {
            Assert.NotEmpty(projection.IdentitySource);
            Assert.NotEmpty(projection.Fields);
            Assert.All(projection.Fields, field =>
            {
                Assert.NotEmpty(field.Source);
                Assert.True(Enum.TryParse<ScalarKind>(field.Kind, out _));
            });
        });
        foreach (var projection in catalog.Projections.Where(p => p.Name is not "state" and not "attribute"))
            Assert.Equal(projection.Name is "observations" or "decisions" or "events"
                ? "Sequence" : "ByIdentity", projection.Order);
        using var mechanisms = JsonDocument.Parse(File.ReadAllText(CatalogFixtures.PathInRoot(
            "docs/specs/mechanisms.json")));
        var ids = mechanisms.RootElement.GetProperty("mechanisms").EnumerateArray()
            .Select(m => m.GetProperty("id").GetString()).ToArray();
        foreach (var fixture in catalog.Fixtures)
        {
            Assert.All(fixture.Mechanisms, id => Assert.Contains(id, ids));
            Assert.NotEmpty(fixture.Limits);
        }
    }

    [Theory]
    [InlineData("paid-effect-renewal")]
    [InlineData("paid-effect-renewal-no-ammo")]
    [InlineData("renewal-warp-entry")]
    [InlineData("two-team-decisions")]
    [InlineData("aoe-missile-arrival")]
    [InlineData("bomb-fuse-aoe")]
    [InlineData("mutual-lethal-tail")]
    public void Reference_entries_bind_the_accepted_input_record_and_bounded_regression(string id)
    {
        var catalog = CatalogFixtures.Read();
        var fixture = Assert.Single(catalog.Fixtures, f => f.Id == id);
        using var source = JsonDocument.Parse(File.ReadAllText(CatalogFixtures.PathInRoot(
            "tests/fixtures/boundary/manifest.json")));
        var entry = Assert.Single(source.RootElement.GetProperty("fixtures").EnumerateArray(),
            f => f.GetProperty("id").GetString() == id);
        Assert.Equal("reference_record_regression", fixture.ComparisonKind);
        Assert.Equal("t102-frozen-boundary-v1", fixture.ProjectionSchema);
        Assert.Equal(102, fixture.Seed);
        Assert.Equal(10, fixture.TimeoutSeconds);
        Assert.Equal(3, fixture.MaxBoundaries);
        Assert.Equal(entry.GetProperty("input").GetString(), fixture.Input);
        Assert.Equal(entry.GetProperty("expected").GetString(), fixture.Expected);
        Assert.Equal(entry.GetProperty("inputSha256").GetString(), fixture.InputSha256);
        Assert.Equal(entry.GetProperty("expectedSha256").GetString(), fixture.ExpectedSha256);
        Assert.Equal(fixture.InputSha256, CatalogFixtures.Sha256(CatalogFixtures.PathInRoot(fixture.Input)));
        Assert.Equal(fixture.ExpectedSha256, CatalogFixtures.Sha256(CatalogFixtures.PathInRoot(fixture.Expected!)));
        Assert.Equal(entry.GetProperty("boundariesUs").EnumerateArray().Select(b => b.GetInt64()).ToArray(),
            fixture.BoundariesUs);
        Assert.Equal(entry.GetProperty("hitAssertion").GetString(), fixture.HitAssertion);
        Assert.Equal(entry.GetProperty("requiredProjection").EnumerateArray().Select(p => p.GetString()).ToArray(),
            fixture.RequiredProjection);
        // Reuses provenance checks and saved/fresh DifferentialRun; never invokes capture or a fake new EVE engine.
        new BoundaryRegressionTests().Fresh_oracle_matches_committed_reference_records(id);
    }

    [Fact]
    public void Attribute_case_uses_the_original_four_boundaries_and_real_compiled_runtime()
    {
        var catalog = CatalogFixtures.Read();
        var fixture = Assert.Single(catalog.Fixtures, f => f.Id == "attribute-relay-four-boundaries");
        Assert.Equal("paired_attribute_differential", fixture.ComparisonKind);
        Assert.Equal("attribute-root-v1", fixture.ProjectionSchema);
        var projection = Assert.Single(catalog.Projections, p => p.Name == "attribute");
        Assert.Equal("State", projection.Order);
        var field = Assert.Single(projection.Fields);
        Assert.Equal("value", field.Name);
        Assert.Equal("DoubleBits", field.Kind);
        Assert.Equal(new long[] { 1, 2, 3, 4 }, fixture.BoundariesUs);
        Assert.Null(fixture.Seed); // This graph/operation case consumes no random samples.
        Assert.Null(fixture.Expected);
        Assert.Equal(5, fixture.TimeoutSeconds);
        Assert.Equal(4, fixture.MaxBoundaries);
        Assert.Equal(fixture.InputSha256, CatalogFixtures.Sha256(CatalogFixtures.PathInRoot(fixture.Input)));
        new AttributeBoundaryDifferentialTests().FourBoundariesCompareFrozenGraphToCompiledModuleRuntime();
        var pair = new AttributeCatalogFixture();
        var receipt = DifferentialRun.Compare(fixture.Id, catalog.SourceCommit, pair.Oracle, pair.Candidate,
            fixture.BoundariesUs, TimeSpan.FromSeconds(fixture.TimeoutSeconds), fixture.MaxBoundaries);
        Assert.True(receipt.Difference.Equal, string.Join("\n", receipt.Difference.Details));
        Assert.Equal(4, receipt.ComparedBoundaries);
        Assert.Null(receipt.FirstFailedBoundary);
        foreach (var time in fixture.BoundariesUs)
        {
            var value = pair.OracleValue(time);
            var missing = Assert.Throws<ProjectionContractException>(() =>
                new BoundaryProjection(time, AttributeCatalogFixture.Schema, new RecordProjection()));
            Assert.Equal("state.value", missing.Path);
            var changed = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(value) ^ 1);
            var difference = ExactDifference.Compare(AttributeCatalogFixture.Project(time, value),
                AttributeCatalogFixture.Project(time, changed));
            Assert.False(difference.Equal);
            Assert.Equal("state.value", Assert.Single(difference.Details).Path);
        }
    }

    [Fact]
    public void B1_and_B2_keep_target_counts_separate_from_absent_actual_workloads()
    {
        var candidates = CatalogFixtures.Read().PerformanceCandidates.EnumerateArray().ToArray();
        Assert.Equal(2, candidates.Length);
        Assert.Equal(new[] { "B1", "B2" }, candidates.Select(c => c.GetProperty("id").GetString()).ToArray());
        foreach (var candidate in candidates)
        {
            Assert.Equal("blocked", candidate.GetProperty("status").GetString());
            Assert.NotEmpty(candidate.GetProperty("reason").GetString()!);
            foreach (var field in new[] { "actualInput", "actualCounts", "results" })
                Assert.Equal(JsonValueKind.Null, candidate.GetProperty(field).ValueKind);
            Assert.Equal(1000, candidate.GetProperty("maxTickWallTimeMs").GetInt32());
            Assert.Equal(1, candidate.GetProperty("simulatedTickSeconds").GetInt32());
            Assert.Equal(300, candidate.GetProperty("sampleSeconds").GetInt32());
        }
        var b1 = candidates[0].GetProperty("targetCounts");
        Assert.Equal(100, b1.GetProperty("ships").GetInt32());
        Assert.Equal(500, b1.GetProperty("attachedEntities").GetInt32());
        Assert.Equal(600, b1.GetProperty("totalEntities").GetInt32());
        var b2 = candidates[1].GetProperty("targetCounts");
        Assert.Equal(100, b2.GetProperty("ships").GetInt32());
        Assert.Equal(JsonValueKind.Null, b2.GetProperty("attachedEntities").ValueKind);
        Assert.Equal(JsonValueKind.Null, b2.GetProperty("totalEntities").ValueKind);
    }
}
