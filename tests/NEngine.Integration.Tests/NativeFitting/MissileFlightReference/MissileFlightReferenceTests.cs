using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

public sealed class MissileFlightReferenceTests
{
    public static TheoryData<string> Cases => new(MissileFlightCases.All.Select(c => c.Id));
    private static string DirectoryPath => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/NativeFitting/MissileFlightReference");
    internal static JsonNode Expected(string name) => JsonNode.Parse(File.ReadAllBytes(
        Path.Combine(DirectoryPath, name + ".json")))!;

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_independent_public_entries_match_approved_original_bytes(string id)
    {
        var c = MissileFlightCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = MissileFlightCases.Files(c, changes);
        using var fixture = new WeaponFixture(files, MissileFlightCases.Input());
        var actual = MissileFlightCapture.Observe(fixture, changes);
        HullJson.Equal(Expected(id), actual, id);
        Assert.True(actual["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(actual["PublicCompileExecuted"]!.GetValue<bool>());
        Assert.False(actual["NoPlan"]!.GetValue<bool>());
        Assert.Null(actual["T113Failure"]); Assert.Null(actual["T114Failure"]);
        Assert.Null(actual["ProjectionFailure"]);
        if (c.Attribute == 0)
        {
            Assert.True(actual["CompileSucceeded"]!.GetValue<bool>());
            Assert.True(actual["ProjectionsCompleted"]!.GetValue<bool>());
            Assert.Null(actual["AnalyzeFailure"]); Assert.Null(actual["CompileFailure"]);
            Assert.Equal(80, actual["Analysis"]!.AsObject().Count);
            Assert.Equal(80, actual["Compile"]!["Analysis"]!.AsObject().Count);
            Assert.Equal(new[] { "Analysis", "EvaluateBase", "ExportGraph", "FitHash", "GraphHash", "Source" },
                actual["Compile"]!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
            HullJson.Equal(actual["Analysis"], actual["Compile"]!["Analysis"], "independent-analysis");
            var flight = actual["Analysis"]!["Weapons"]!["launcher1"]!["MissileFlight"]!;
            Assert.Equal(Bits(6450), flight["SpeedMetersPerSecond"]!.GetValue<string>());
            Assert.Equal(Bits(100), flight["SignatureRadiusMeters"]!.GetValue<string>());
            var values = actual["Sources"]!["FlightInventory"]![0]!["Values"]!.AsArray();
            var speed = values.Single(v => v!["AttributeId"]!.GetValue<int>() == 37)!;
            Assert.Equal(Bits(4300), speed["Raw"]!["Value"]!.GetValue<string>());
            Assert.Equal(Bits(6450), speed["FinalTrace"]!["Value"]!.GetValue<string>());
            Assert.NotEmpty(speed["Modifiers"]!.AsArray());
            foreach (var binding in speed["Bindings"]!.AsArray())
            {
                Assert.Equal(binding!["Modifier"]!["SourceId"]!.GetValue<string>(),
                    binding["SourceInstance"]!["Id"]!.GetValue<string>());
                Assert.NotNull(binding["Effect"]);
            }
            var shipTrace = actual["Analysis"]!["Attributes"]!["ship/657"]!;
            Assert.Equal(Bits(10), shipTrace["BaseValue"]!.GetValue<string>());
            Assert.Equal(Bits(50), shipTrace["Value"]!.GetValue<string>());
            Assert.Equal("skill.3334/280", Assert.Single(shipTrace["Dependencies"]!.AsArray())!.GetValue<string>());
            var skill = actual["Compile"]!["ExportGraph"]!["Graph"]!["Items"]!.AsArray()
                .Single(i => i!["Id"]!.GetValue<string>() == "skill.3334")!;
            Assert.Equal(Bits(5), skill["Attributes"]!["280"]!["Value"]!.GetValue<string>());
            Assert.Equal("pilot_skill_level", skill["Attributes"]!["280"]!["Origin"]!.GetValue<string>());
        }
        else
        {
            Assert.False(actual["CompileSucceeded"]!.GetValue<bool>());
            Assert.False(actual["ProjectionsCompleted"]!.GetValue<bool>());
            Assert.Null(actual["Analysis"]); Assert.Null(actual["Compile"]);
            foreach (var entry in new[] { "AnalyzeFailure", "CompileFailure" })
            {
                var failure = actual[entry]!.AsObject();
                Assert.Equal(new[] { "Code", "Details", "Issues", "Message" },
                    failure.Select(p => p.Key).Order(StringComparer.Ordinal));
                Assert.Equal(c.SignatureUnit ? "EVE_UNIT" : "EVE_MISSILE_FLIGHT",
                    failure["Code"]!.GetValue<string>());
                Assert.Equal(c.SignatureUnit ? "charge.launcher1/552"
                    : "Positive flight speed, lifetime and HP required.", failure["Message"]!.GetValue<string>());
                Assert.Null(failure["Details"]); Assert.Null(failure["Issues"]);
            }
        }
        foreach (var instance in fixture.Plan.Instances.Where(i => i.CategoryId == 8))
        {
            Assert.False(instance.Attributes.ContainsKey(552));
            var value = fixture.Data.Attribute(instance.TypeId, 552, allowDeclaredDefault: true);
            Assert.Equal(EveAttributeValueOrigin.DeclaredDefault, value.Origin);
            StaticDataFixture.Bits(100, value.Value);
        }
    }

    [Fact]
    public void Actual_capture_probe_sources_locks_sdk_and_raw_loaded_binaries_match_identity()
    {
        HullCapture.CheckOriginals();
        HullJson.Equal(Expected("identity"), JsonSerializer.SerializeToNode(MissileFlightIdentity.Read(),
            CalibrationCapture.Options), "identity");
    }

    [Theory]
    [InlineData("missing-field")]
    [InlineData("null")]
    [InlineData("bits")]
    [InlineData("array-order")]
    [InlineData("source-order")]
    [InlineData("source-field")]
    [InlineData("message")]
    [InlineData("raw-negative-zero")]
    public void Strict_comparator_itself_rejects_each_independent_corruption(string corruption)
    {
        var expected = Expected(corruption == "message" ? "caracal-speed-zero" : "caracal-original");
        var actual = expected.DeepClone();
        switch (corruption)
        {
            case "missing-field": actual["Compile"]!.AsObject().Remove("EvaluateBase"); break;
            case "null": actual["T113Failure"] = new JsonObject(); break;
            case "bits":
                actual["Analysis"]!["Weapons"]!["launcher1"]!["MissileFlight"]!["Hitpoints"]
                    = "8000000000000000"; break;
            case "array-order": Swap(actual["Compile"]!["ExportGraph"]!["Graph"]!["Items"]!.AsArray()); break;
            case "source-order":
                var source = actual["Sources"]!["FlightInventory"]![0]!["Values"]![0]!
                    ["Definition"]!["Record"]!["Sources"]!.AsArray();
                if (source.Count == 1)
                {
                    // Two distinct source Lines form a finite ordering control, without inventing a real trace.
                    var second = source[0]!.DeepClone();
                    second["Line"] = second["Line"]!.GetValue<int>() + 1;
                    source.Add(second); expected = actual.DeepClone();
                }
                Swap(source); break;
            case "source-field":
                actual["Sources"]!["FlightInventory"]![0]!["Values"]![0]!["Definition"]!
                    ["Record"]!["Sources"]![0]!["Line"] = -1; break;
            case "message": actual["CompileFailure"]!["Message"] = "altered message"; break;
            case "raw-negative-zero":
                expected = JsonNode.Parse("{\"Raw\":{\"value\":0.0}}")!;
                actual = JsonNode.Parse("{\"Raw\":{\"value\":-0.0}}")!; break;
        }
        Assert.IsAssignableFrom<XunitException>(Record.Exception(() => HullJson.Equal(expected, actual, corruption)));
    }

    private static string Bits(double value) => BitConverter.DoubleToInt64Bits(value).ToString("x16");
    private static void Swap(JsonArray array)
    {
        Assert.True(array.Count >= 2);
        var first = array[0]!.DeepClone();
        var second = array[1]!.DeepClone();
        array[0] = second; array[1] = first;
    }
}
