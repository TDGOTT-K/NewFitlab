using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;

public sealed class FinalWeaponReferenceTests
{
    public static TheoryData<string> Cases => new(FinalWeaponCases.All.Select(c => c.Id));
    private static JsonNode Expected(string name) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(
        StaticDataFixture.Root, "tests/NEngine.Integration.Tests/NativeFitting/FinalWeaponReference",
        name + ".json")))!;

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_public_analysis_and_independent_compile_match_approved_reference(string id)
    {
        var c = FinalWeaponCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = WeaponCases.Files(c, changes);
        using var fixture = new WeaponFixture(files, WeaponCases.Input(c));
        var actual = FinalWeaponObservation.Read(fixture, c, changes);
        HullJson.Equal(Expected(id), actual, id);
        Assert.True(actual["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(actual["PublicCompileExecuted"]!.GetValue<bool>());
        Assert.False(actual["NoPlan"]!.GetValue<bool>());
        Assert.Null(actual["T113Failure"]); Assert.Null(actual["T114Failure"]);
        Assert.Null(actual["ProjectionFailure"]);
        if (c.Attribute == 0)
        {
            Assert.Null(actual["AnalyzeFailure"]); Assert.Null(actual["CompileFailure"]);
            Assert.True(actual["CompileSucceeded"]!.GetValue<bool>());
            Assert.NotNull(actual["Analysis"]);
            var compiled = actual["Compile"]!.AsObject();
            Assert.Equal(new[] { "Analysis", "Source", "FitHash", "GraphHash", "ExportGraph", "EvaluateBase" },
                compiled.Select(p => p.Key));
            Assert.NotEmpty(compiled["EvaluateBase"]!.AsObject());
            Assert.NotEmpty(compiled["ExportGraph"]!["Graph"]!["Items"]!.AsArray());
        }
        else
        {
            Assert.Null(actual["Analysis"]); Assert.Null(actual["Compile"]);
            Assert.False(actual["CompileSucceeded"]!.GetValue<bool>());
            var code = c.Attribute switch { 292 => "EVE_WEAPON_VALUE", 160 => "TURRET_PARAMETERS",
                654 => "MISSILE_APPLICATION_PARAMETERS", _ => throw new InvalidOperationException() };
            var message = c.Attribute switch
            {
                292 => "launcher1", 160 => "Positive tracking/resolution and nonnegative falloff required.",
                654 => "Positive finite explosion radius, velocity and reduction exponent required.",
                _ => throw new InvalidOperationException(),
            };
            foreach (var name in new[] { "AnalyzeFailure", "CompileFailure" })
            {
                var failure = actual[name]!.AsObject();
                Assert.Equal(new[] { "Code", "Message", "Details", "Issues" }, failure.Select(p => p.Key));
                Assert.Equal(code, failure["Code"]!.GetValue<string>());
                Assert.Equal(message, failure["Message"]!.GetValue<string>());
                Assert.Null(failure["Details"]); Assert.Null(failure["Issues"]);
            }
        }
    }

    [Fact]
    public void Original_files_requests_frozen_sources_locks_and_capture_source_retain_identity()
    {
        HullCapture.CheckOriginals();
        HullJson.Equal(Expected("identity"), JsonSerializer.SerializeToNode(FinalWeaponIdentity.Read(),
            CalibrationCapture.Options), "identity");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Controls_change_only_one_raw_value_and_affected_provenance_hash(string id)
    {
        var c = FinalWeaponCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = WeaponCases.Files(c, changes);
        FinalWeaponControls.Verify(c, files, changes);
        HullJson.Equal(Expected(id)["Changes"], changes, id + "/changes");
        Assert.Equal(Expected(id)["InputSha256"]!.GetValue<string>(), StaticDataFixture.Hash(WeaponCases.Input(c)));
    }

    [Theory]
    [InlineData("missing-field")]
    [InlineData("null")]
    [InlineData("bits")]
    [InlineData("array-order")]
    [InlineData("source-order")]
    [InlineData("source-field")]
    [InlineData("message")]
    [InlineData("negative-zero")]
    public void Comparator_rejects_complete_reference_corruptions(string corruption)
    {
        var expected = Expected(corruption == "message" ? "rifter-tracking-zero" : "rifter-original");
        var actual = expected.DeepClone();
        switch (corruption)
        {
            case "missing-field": actual["Compile"]!.AsObject().Remove("Source"); break;
            case "null": actual["T113Failure"] = new JsonObject(); break;
            case "bits": actual["Analysis"]!["Weapons"]!["gun1"]!["CycleSeconds"] = "8000000000000000"; break;
            case "array-order": Swap(actual["Compile"]!["ExportGraph"]!["Graph"]!["Items"]!.AsArray()); break;
            case "source-order":
                var sources = expected["FinalSources"]!["Inputs"]![0]!["Attributes"]![0]!["Instance"]!
                    ["Source"]!["Sources"]!.AsArray();
                var second = Assert.Single(sources)!.DeepClone();
                second["Line"] = second["Line"]!.GetValue<int>() + 1;
                sources.Add(second);
                actual = expected.DeepClone();
                Swap(actual["FinalSources"]!["Inputs"]![0]!["Attributes"]![0]!["Instance"]!
                    ["Source"]!["Sources"]!.AsArray());
                break;
            case "source-field":
                actual["FinalSources"]!["Inputs"]![0]!["Attributes"]![0]!["Instance"]!["Source"]!["Id"] = 501;
                break;
            case "message": actual["CompileFailure"]!["Message"] = "altered message"; break;
            case "negative-zero":
                expected = JsonNode.Parse("{\"raw\":0.0}")!;
                actual = JsonNode.Parse("{\"raw\":-0.0}")!; break;
        }
        Assert.NotNull(Record.Exception(() => HullJson.Equal(expected, actual, corruption)));
    }

    private static void Swap(JsonArray array)
    {
        Assert.True(array.Count >= 2);
        var first = array[0]!.DeepClone();
        var second = array[1]!.DeepClone();
        array[0] = second; array[1] = first;
    }

}
