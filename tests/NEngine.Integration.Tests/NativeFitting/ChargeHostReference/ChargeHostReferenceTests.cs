using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ChargeHostReference;

public sealed class ChargeHostReferenceTests
{
    private static string DirectoryPath => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/NativeFitting/ChargeHostReference");
    public static IEnumerable<object[]> Cases => HostCases.All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_public_results_and_real_admission_boundaries_match_frozen_observation(string id)
    {
        var c = HostCases.All.Single(c => c.Id == id);
        var directory = Path.Combine(StaticDataFixture.Root, "artifacts/T145", Guid.NewGuid().ToString("N"));
        var actual = HostCapture.Observe(c, directory, out var control);
        ExactJson.Equal(Read("controls.json")[id], control, id + "/control");
        ExactJson.Equal(Read("expected.json")[id], actual, id + "/complete-public-result");
        Assert.True(actual["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(control["T113Admitted"]!.GetValue<bool>());
        Assert.Equal(c.Independent, actual["IndependentPublicObservation"]!.GetValue<bool>());
        Assert.Equal(!c.Independent, control["T114Admitted"]!.GetValue<bool>());
        if (c.Independent)
        {
            Assert.Null(control["SourceManifestSha256"]);
            Assert.Null(actual["PairSources"]);
            Assert.Equal(4, actual["T114Failure"]!["Category"]!.GetValue<int>());
            Assert.Equal(control["OriginalManifestSha256"]!.GetValue<string>(),
                control["DerivedManifestSha256"]!.GetValue<string>());
        }
        else Assert.NotNull(control["SourceManifestSha256"]);
        if (actual["AnalyzeFailure"] is { } failure)
        {
            Assert.Null(actual["Analysis"]);
            Assert.Equal(new[] { "Code", "Details", "Issues", "Message" },
                failure.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
            Assert.Null(failure["Details"]); Assert.Null(failure["Issues"]);
        }
    }

    [Fact]
    public void Raw_loaded_core_sources_and_all_original_files_remain_exact()
        => ExactJson.Equal(Read("identity.json"),
            JsonSerializer.SerializeToNode(HostCapture.Identity(), CalibrationCapture.Options), "identity");

    [Fact]
    public void Controls_isolate_order_changes_and_preserve_legal_bad_twins()
    {
        var controls = Read("controls.json");
        var forward = controls["two-bad-forward"]!["AlteredInput"]!.DeepClone();
        var reverse = controls["two-bad-reverse"]!["AlteredInput"]!.DeepClone();
        var items = reverse["items"]!.AsArray();
        var first = items[0]!; items.RemoveAt(0); items.Insert(1, first);
        ExactJson.Equal(forward, reverse, "only-two-bad-order");
        foreach (var prefix in new[] { "same-state", "occupied" })
        {
            var legal = controls[prefix + "-legal"]!;
            var bad = controls[prefix + "-bad"]!;
            ExactJson.Equal(legal["Changes"], bad["Changes"], prefix + "/same-data");
            ExactJson.Equal(legal["Files"], bad["Files"], prefix + "/same-files");
            var restored = bad["AlteredInput"]!.DeepClone();
            restored["items"]![0]!["chargeTypeId"] = 178;
            ExactJson.Equal(legal["AlteredInput"], restored, prefix + "/only-pair-change");
        }
        var expected = Read("expected.json");
        Assert.Equal("EVE_CHARGE_INCOMPATIBLE",
            expected["two-bad-forward"]!["AnalyzeFailure"]!["Code"]!.GetValue<string>());
        Assert.Equal("EVE_CHARGE_SIZE",
            expected["two-bad-reverse"]!["AnalyzeFailure"]!["Code"]!.GetValue<string>());
        Assert.Equal("EVE_ITEM_STATE",
            expected["structure-before-bad"]!["AnalyzeFailure"]!["Code"]!.GetValue<string>());
        Assert.Equal("EVE_CHARGE_INCOMPATIBLE",
            expected["structure-after-bad"]!["AnalyzeFailure"]!["Code"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("missing-field")]
    [InlineData("extra-field")]
    [InlineData("null")]
    [InlineData("array-order")]
    [InlineData("one-bit")]
    [InlineData("diagnostic")]
    public void Exact_comparison_rejects_field_null_order_bit_and_diagnostic_changes(string mutation)
    {
        var original = Read("expected.json")["same-state-legal"]!;
        var changed = original.DeepClone();
        switch (mutation)
        {
            case "missing-field": changed["Analysis"]!.AsObject().Remove("Warnings"); break;
            case "extra-field": changed["Analysis"]!["Extra"] = false; break;
            case "null": changed["AnalyzeFailure"] = new JsonObject(); break;
            case "array-order":
                var sources = changed["PairSources"]!.AsArray();
                var first = sources[0]!; sources.RemoveAt(0); sources.Add(first); break;
            case "one-bit":
                var number = FindBits(changed["Analysis"]!);
                var bits = Convert.ToUInt64(number.Value!.GetValue<string>(), 16);
                number.Parent[number.Key] = (bits ^ 1UL).ToString("x16"); break;
            case "diagnostic": changed["Analysis"]!["Errors"]!.AsArray().Clear(); break;
        }
        Assert.NotNull(Record.Exception(() => ExactJson.Equal(original, changed, mutation)));
    }

    private static (JsonObject Parent, string Key, JsonNode? Value) FindBits(JsonNode node)
    {
        foreach (var item in Walk(node))
            if (item.Value is JsonValue value && value.TryGetValue<string>(out var text)
                && text.Length == 16 && text.All(Uri.IsHexDigit)) return item;
        throw new InvalidOperationException("No IEEE64 value in the complete frozen Analysis.");
    }
    private static IEnumerable<(JsonObject Parent, string Key, JsonNode? Value)> Walk(JsonNode node)
    {
        if (node is JsonObject obj)
            foreach (var item in obj)
            {
                yield return (obj, item.Key, item.Value);
                if (item.Value is not null)
                    foreach (var nested in Walk(item.Value)) yield return nested;
            }
        else if (node is JsonArray array)
            foreach (var child in array)
                if (child is not null)
                    foreach (var nested in Walk(child)) yield return nested;
    }
    private static JsonObject Read(string file)
        => JsonNode.Parse(File.ReadAllBytes(Path.Combine(DirectoryPath, file)))!.AsObject();
}
