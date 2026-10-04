using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.ChargeReference;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullReference;

public sealed class HullReferenceTests
{
    private static string DirectoryPath => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/NativeFitting/HullReference");
    public static IEnumerable<object[]> Cases => HullCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Full_public_analysis_or_exception_and_sources_match_frozen_capture(string id)
    {
        var c = HullCases.All.Single(c => c.Id == id);
        var changes = new JsonArray();
        var files = HullCases.Files(c, changes);
        var request = HullCases.Request(c);
        files.Seal();
        var data = files.Compile();
        Assert.Null(data.Error); Assert.NotNull(data.Data);
        var instance = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
        Assert.Null(instance.Error); Assert.NotNull(instance.Plan);
        var control = JsonSerializer.SerializeToNode(HullCapture.Control(c, files, request, changes,
            data.Error, instance.Error, instance.Plan), CalibrationCapture.Options)!;
        HullJson.Equal(Read("controls.json")[id], control, id + "/control");
        using var fixture = new EffectFixture(files, request);
        HullJson.Equal(Read("expected.json")[id], HullCapture.Observe(fixture, request), id);
        HullJson.Equal(Read("sources.json")[id],
            JsonSerializer.SerializeToNode(HullSources.Read(fixture), CalibrationCapture.Options), id + "/sources");
        Assert.Equal(EveFitPendingStatus.Pending, instance.Plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, instance.Plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, instance.Plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, instance.Plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, instance.Plan.Resources);
    }

    [Theory]
    [InlineData("original")]
    [InlineData("group-mismatch")]
    public void Compile_is_observed_independently_including_snapshot_and_all_exception_fields(string id)
    {
        var c = HullCases.All.Single(c => c.Id == id);
        var request = HullCases.Request(c);
        using var fixture = new EffectFixture(HullCases.Files(c, []), request);
        HullJson.Equal(Read("expected.json")["Compile"]![id],
            ChargeCapture.Compile(fixture, request), id + "/Compile");
    }

    [Fact]
    public void Raw_loaded_core_original_input_and_all_31_files_keep_their_recorded_identity()
    {
        HullCapture.CheckOriginals();
        HullJson.Equal(Read("identity.json"),
            JsonSerializer.SerializeToNode(HullCapture.Identity(), CalibrationCapture.Options), "identity");
        Assert.Equal(HullCases.All.Select(c => c.Id).Append("Compile").Order(StringComparer.Ordinal),
            Read("expected.json").Select(p => p.Key).Order(StringComparer.Ordinal));
        foreach (var file in new[] { "controls.json", "sources.json" })
            Assert.Equal(HullCases.All.Select(c => c.Id).Order(StringComparer.Ordinal),
                Read(file).Select(p => p.Key).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("missing-field")]
    [InlineData("extra-field")]
    [InlineData("array-order")]
    [InlineData("null")]
    [InlineData("bit")]
    [InlineData("signed-zero")]
    [InlineData("kind")]
    public void Exact_comparator_rejects_bounded_corruptions(string corruption)
    {
        var expected = JsonNode.Parse("{\"a\":[1,2],\"n\":null,\"v\":\"0000000000000000\",\"z\":0}")!;
        var changed = expected.DeepClone().AsObject();
        switch (corruption)
        {
            case "missing-field": changed.Remove("n"); break;
            case "extra-field": changed["extra"] = null; break;
            case "array-order": changed["a"] = new JsonArray(2, 1); break;
            case "null": changed["n"] = new JsonArray(); break;
            case "bit": changed["v"] = "0000000000000001"; break;
            case "signed-zero": changed["z"] = JsonNode.Parse("-0.0"); break;
            case "kind": changed["z"] = "0"; break;
        }
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => HullJson.Equal(expected, changed, corruption));
        HullJson.Equal(expected, expected.DeepClone(), "unchanged");
    }

    private static JsonObject Read(string file)
        => JsonNode.Parse(File.ReadAllBytes(Path.Combine(DirectoryPath, file)))!.AsObject();
}
