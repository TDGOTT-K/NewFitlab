using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Core.Fitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.QualificationReference;

public sealed class CalibrationReferenceTests
{
    private static string DirectoryPath => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/NativeFitting/QualificationReference");

    public static IEnumerable<object[]> Cases => CalibrationCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Public_analyze_preserves_complete_resource_rows_diagnostics_bits_and_faults(string id)
    {
        var c = CalibrationCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = CalibrationCases.Files(c, changes);
        var request = CalibrationCases.Request(c);
        using var fixture = new EffectFixture(files, request);
        var expected = Read("expected.json")[id]!;
        var actual = CalibrationCapture.Observe(fixture, request, out _);
        Equal(expected, actual, id);
        var control = Read("controls.json")[id]!;
        Equal(control["Changes"], changes, id + "/Changes");
        Assert.Equal(control["DerivedManifestSha256"]!.GetValue<string>(),
            StaticDataFixture.Hash(files.ManifestBytes));
        Assert.Equal(control["InputSha256"]!.GetValue<string>(), fixture.Plan.InputSha256);
        Assert.Equal(control["SubsetSha256"]!.GetValue<string>(), fixture.Plan.SubsetSha256);
        Assert.Equal(control["SourceManifestSha256"]!.GetValue<string>(), fixture.Plan.SourceManifestSha256);
        if (actual["AnalyzeFailure"] is not null)
        {
            Assert.Null(actual["Analysis"]);
            Assert.Null(actual["AnalyzeFailure"]!["Details"]);
        }
        else
        {
            Assert.Null(actual["AnalyzeFailure"]);
            Assert.True(actual["Analysis"]!["StaticCoverageComplete"]!.GetValue<bool>());
        }
        Legacy(id, actual);
    }

    [Theory]
    [InlineData("two-rig-exact", true)]
    [InlineData("two-rig-exceeded", false)]
    public void Analyze_warning_and_compile_rejection_are_distinct_public_entries(string id, bool succeeds)
    {
        var c = CalibrationCases.All.Single(c => c.Id == id);
        var request = CalibrationCases.Request(c);
        using var fixture = new EffectFixture(CalibrationCases.Files(c, []), request);
        var engine = new EveFitting(fixture.Store, useAnalysisCache: false);
        var input = Wire.Parse<EveFitRequest>(request.ToJsonString());
        var analysis = engine.Analyze(input);
        Assert.Empty(analysis.Errors);
        var resource = analysis.Resources.Single(r => r.Id == "calibration");
        StaticDataFixture.Bits(400, resource.Used);
        StaticDataFixture.Bits(succeeds ? 400 : 399, resource.Capacity);
        StaticDataFixture.Bits(succeeds ? 0 : -1, resource.Remaining);
        Assert.Equal(succeeds, resource.WithinCapacity);
        if (succeeds)
        {
            Assert.Empty(analysis.Warnings);
            Assert.NotNull(engine.Compile(input).ExportGraph());
        }
        else
        {
            Assert.Equal("RESOURCE_EXCEEDED", Assert.Single(analysis.Warnings).Code);
            var failure = Assert.Throws<EngineException>(() => engine.Compile(input));
            Assert.Equal("EVE_COMPILE_COVERAGE", failure.Code);
            Assert.Equal("Only admitted, resource-valid fixed fitting graphs can be compiled.", failure.Message);
            Assert.Null(failure.Details);
        }
    }

    // Compare existing CPU/PG and six fault controls without rewriting their frozen expectations.
    private static void Legacy(string id, JsonObject actual)
    {
        var faults = new[] { "cpu-negative", "pg-negative", "cpu-unit", "pg-unit",
            "cpu-negative-pg-unit", "cpu-exceeded-pg-unit" };
        if (faults.Contains(id, StringComparer.Ordinal))
        {
            var old = JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
                "evidence/qualification-rule-preflight/round1/results.json")))!["Outcomes"]!.AsArray()
                .Single(r => r!["Id"]!.GetValue<string>() == id)!;
            Equal(old["AnalyzeFailure"], actual["AnalyzeFailure"], id + "/legacy-failure");
            Assert.Null(old["Analysis"]); Assert.Null(actual["Analysis"]);
            return;
        }
        var legacyId = id switch
        {
            "cpu-only" => "rifter-cpu-only-candidate", "pg-only" => "rifter-pg-only-candidate",
            "rifter-original" or "rifter-conflict" or "rifter-offline-conflict" or "rifter-slot31" => id,
            _ => null,
        };
        if (legacyId is null) return;
        var row = JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "evidence/ordinary-qualification-preflight/round2/results.json")))!["Outcomes"]!.AsArray()
            .Single(r => r!["Id"]!.GetValue<string>() == legacyId)!["Analysis"]!;
        foreach (var field in new[] { "Errors", "Warnings", "Resources" })
        {
            object value = field == "Resources"
                ? JsonSerializer.Deserialize<List<ResourceUsage>>(row[field]!.ToJsonString())!
                : JsonSerializer.Deserialize<List<FitIssue>>(row[field]!.ToJsonString())!;
            Equal(JsonSerializer.SerializeToNode(value, CalibrationCapture.Options), actual["Analysis"]![field],
                id + "/legacy-" + field);
        }
    }

    private static JsonObject Read(string file)
        => JsonNode.Parse(File.ReadAllBytes(Path.Combine(DirectoryPath, file)))!.AsObject();

    private static void Equal(JsonNode? expected, JsonNode? actual, string path)
    {
        if (expected is JsonObject e && actual is JsonObject a)
        {
            Assert.Equal(e.Select(p => p.Key).Order(StringComparer.Ordinal),
                a.Select(p => p.Key).Order(StringComparer.Ordinal));
            foreach (var pair in e) Equal(pair.Value, a[pair.Key], path + "/" + pair.Key);
        }
        else if (expected is JsonArray es && actual is JsonArray items)
        {
            Assert.Equal(es.Count, items.Count);
            for (var i = 0; i < es.Count; i++) Equal(es[i], items[i], path + "/" + i);
        }
        else Assert.True(JsonNode.DeepEquals(expected, actual),
            path + ": expected " + expected?.ToJsonString() + "; actual " + actual?.ToJsonString());
    }
}
