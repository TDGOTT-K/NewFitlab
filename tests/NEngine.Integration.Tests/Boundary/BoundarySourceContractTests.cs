using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace NEngine.Integration.Tests.Boundary;

public sealed class BoundarySourceContractTests
{
    [Fact]
    public void Unexecuted_anchor_candidates_stay_outside_the_registered_phase_contract()
    {
        var root = BoundaryFiles.Root();
        using var contract = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "docs", "contracts", "phase-contract.json")));
        var document = contract.RootElement;
        Assert.Equal("d45e7547f6daba2a9d94707ac30d85b2e60b59c8", document.GetProperty("source_commit").GetString());
        Assert.False(document.GetProperty("runtime_registration_enabled").GetBoolean());
        Assert.Equal(30, document.GetProperty("stages").GetArrayLength());
        Assert.Equal(document.GetProperty("source_sha256").GetString(),
            Sha256(Path.Combine(root, document.GetProperty("source").GetString()!)));
        var verified = document.GetProperty("nested_contracts").EnumerateArray().ToArray();
        Assert.NotEmpty(verified);
        Assert.Equal(verified.Length, verified.Select(c => c.GetProperty("id").GetString()).Distinct().Count());
        using var manifest = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "boundary", "manifest.json")));
        foreach (var condition in verified)
        {
            Assert.Equal("source_condition_with_fixture_outcome", condition.GetProperty("evidence_kind").GetString());
            var source = condition.GetProperty("source").GetString()!;
            Assert.Contains(source, new[] { document.GetProperty("source").GetString(),
                "oracle/raw/src/src/NEngine.Core/Simulation.WarpEntry.cs" });
            var binding = Assert.Single(manifest.RootElement.GetProperty("sourceFiles").EnumerateArray(),
                s => s.GetProperty("path").GetString() == source);
            Assert.Equal(binding.GetProperty("sha256").GetString(), Sha256(Path.Combine(root, source)));
            AssertAnchor(root, condition);
            Assert.NotNull(typeof(BoundaryHitTests).GetMethod(condition.GetProperty("hit_assertion").GetString()!));
            foreach (var fixture in condition.GetProperty("fixture_ids").EnumerateArray())
                Assert.Contains(manifest.RootElement.GetProperty("fixtures").EnumerateArray(),
                    f => f.GetProperty("id").GetString() == fixture.GetString()
                        && f.GetProperty("status").GetString() == "reference_record_and_hit_assertions_passed");
        }
        using var candidateDocument = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "boundary", "nested-anchor-candidates.json")));
        var candidates = candidateDocument.RootElement;
        Assert.Equal("unexecuted_candidates_not_phase_contract", candidates.GetProperty("status").GetString());
        foreach (var source in candidates.GetProperty("source_sha256").EnumerateObject())
            Assert.Equal(source.Value.GetString(), Sha256(Path.Combine(root, source.Name)));
        var conditions = candidates.GetProperty("anchors").EnumerateArray().ToArray();
        Assert.NotEmpty(conditions);
        Assert.Equal(conditions.Length, conditions.Select(c => c.GetProperty("id").GetString()).Distinct().Count());
        foreach (var condition in conditions)
        {
            Assert.Equal("source_condition_not_dynamic_trace", condition.GetProperty("evidence_kind").GetString());
            var source = condition.GetProperty("source").GetString()!;
            Assert.Contains(source, new[]
            {
                "oracle/raw/src/src/NEngine.Core/Simulation.cs", "oracle/raw/src/src/NEngine.Core/Effects.cs"
            });
            Assert.DoesNotContain(verified,
                c => c.GetProperty("id").GetString() == condition.GetProperty("id").GetString());
            AssertAnchor(root, condition);
        }
    }

    private static void AssertAnchor(string root, JsonElement condition)
    {
        var lines = File.ReadAllLines(Path.Combine(root, condition.GetProperty("source").GetString()!));
        var line = condition.GetProperty("line").GetInt32();
        Assert.InRange(line, 1, lines.Length);
        Assert.Equal(condition.GetProperty("anchor").GetString(), lines[line - 1].Trim());
    }

    internal static string Sha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
