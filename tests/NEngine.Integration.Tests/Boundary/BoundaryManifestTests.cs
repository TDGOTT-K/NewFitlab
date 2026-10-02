using System.Text.Json;
using NEngine.Core;
using Xunit;

namespace NEngine.Integration.Tests.Boundary;

public sealed class BoundaryManifestTests
{
    [Fact]
    public void All_six_reference_categories_keep_independent_equivalence_and_registration_gated()
    {
        var root = BoundaryFiles.Root();
        using var manifest = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "boundary", "manifest.json")));
        var document = manifest.RootElement;
        var fixtures = document.GetProperty("fixtures").EnumerateArray().ToArray();
        var categories = new[] { "paid-effect-renewal", "renewal-warp-entry", "two-team-decisions",
            "aoe-missile-arrival", "bomb-fuse-aoe", "mutual-lethal-tail" };
        Assert.Equal("reference_record_regression", document.GetProperty("comparisonKind").GetString());
        Assert.Equal("complete_reference_record_regression", document.GetProperty("status").GetString());
        Assert.True(document.GetProperty("acceptanceComplete").GetBoolean());
        Assert.False(document.GetProperty("newEveEquivalence").GetBoolean());
        Assert.False(document.GetProperty("runtimeRegistrationEnabled").GetBoolean());
        Assert.Equal("T110", document.GetProperty("newEveEquivalenceTask").GetString());
        Assert.Equal(6, document.GetProperty("requiredCategoryCount").GetInt32());
        Assert.Equal(6, document.GetProperty("completedReferenceCategoryCount").GetInt32());
        Assert.Equal(6, fixtures.Select(f => f.GetProperty("category").GetString()).Distinct().Count());
        Assert.Equal(7, fixtures.Length);
        Assert.Equal(7, document.GetProperty("completedReferenceFixtureCount").GetInt32());
        Assert.Equal(15, document.GetProperty("comparedBoundaries").GetInt32());
        Assert.Equal(15, fixtures.Sum(f => f.GetProperty("comparedBoundaries").GetInt32()));
        Assert.Empty(document.GetProperty("blockers").EnumerateArray());
        foreach (var fixture in fixtures)
        {
            Assert.Equal("reference_record_and_hit_assertions_passed", fixture.GetProperty("status").GetString());
            Assert.Equal(fixture.GetProperty("boundariesUs").GetArrayLength(),
                fixture.GetProperty("comparedBoundaries").GetInt32());
            Assert.Equal(JsonValueKind.String, fixture.GetProperty("expected").ValueKind);
            var hit = typeof(BoundaryHitTests).GetMethod(fixture.GetProperty("hitAssertion").GetString()!);
            Assert.NotNull(hit);
            Assert.Single(hit.GetCustomAttributes(typeof(FactAttribute), false));
        }
        var remaining = document.GetProperty("remaining").EnumerateArray().Select(v => v.GetString()!).ToArray();
        foreach (var category in categories)
        {
            Assert.Single(fixtures, f => f.GetProperty("id").GetString() == category);
            Assert.Contains(remaining, r => r.StartsWith("T110 " + category + ":", StringComparison.Ordinal));
        }
        Assert.Equal(fixtures.Select(f => f.GetProperty("captureOracleDllSha256").GetString()).Distinct().Order(),
            document.GetProperty("captureOracleDllSha256s").EnumerateArray().Select(v => v.GetString()).Order());
        using var contract = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "docs", "contracts", "phase-contract.json")));
        var phase = contract.RootElement;
        Assert.False(phase.GetProperty("runtime_registration_enabled").GetBoolean());
        Assert.Equal("T102", phase.GetProperty("reference_baseline_task").GetString());
        Assert.Equal("T110", phase.GetProperty("new_eve_equivalence_task").GetString());
        Assert.Contains("T110", phase.GetProperty("runtime_registration_requires").EnumerateArray()
            .Select(v => v.GetString()));
        Assert.Equal(30, phase.GetProperty("stages").GetArrayLength());
        var evidence = phase.GetProperty("fixture_evidence");
        Assert.Equal(6, evidence.GetProperty("completed_reference_categories").GetInt32());
        Assert.Equal(7, evidence.GetProperty("completed_reference_fixtures").GetInt32());
        Assert.Equal(15, evidence.GetProperty("compared_boundaries").GetInt32());
        Assert.True(evidence.GetProperty("acceptance_complete").GetBoolean());
        Assert.False(evidence.GetProperty("new_eve_equivalence").GetBoolean());
    }

    [Fact]
    public void Retained_admission_failures_keep_original_bytes_and_warp_status_rejection()
    {
        var root = BoundaryFiles.Root();
        using var manifest = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "boundary", "manifest.json")));
        var reproductions = manifest.RootElement.GetProperty("retainedReproductions").EnumerateArray().ToArray();
        Assert.Equal(2, reproductions.Length);
        foreach (var reproduction in reproductions)
        {
            Assert.Equal(reproduction.GetProperty("inputSha256").GetString(), BoundarySourceContractTests.Sha256(
                Path.Combine(root, reproduction.GetProperty("input").GetString()!)));
            Assert.Equal(JsonValueKind.Null, reproduction.GetProperty("referenceRecord").ValueKind);
        }
        var input = BoundaryFiles.Read<BoundaryInput>(Path.Combine(root, "tests", "fixtures", "boundary",
            "renewal-warp-entry.warp-status-failure.input.json"));
        var rejection = Assert.Throws<EngineException>(() => new OracleBoundaryAdapter(input).Advance(0));
        Assert.Equal("WARP_STATUS", rejection.Code);
    }
}
