using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Propulsion;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

public sealed class WarpSourceRecordingTests(ITestOutputHelper output)
{
    [Fact]
    public void Natural447_active_overheated_level2_keeps_all_original_assertions()
        => new WarpSourceTests().Natural_sources_match_full_public_graph_and_bits(447, true, 2);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Existing_natural447_hot_states_share_capture_in_one_process(bool hot)
    {
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        new WarpSourceTests().Natural_sources_match_full_public_graph_and_bits(447, hot, 2);
        output.WriteLine($"T191_CAPTURE process={Environment.ProcessId}; hot={hot}; "
            + $"runtime_before={before}; runtime_after={Bytes(runtime)}");
    }

    [Theory]
    [InlineData("metadata-range")]
    [InlineData("unit-1350")]
    [InlineData("missing-1470")]
    [InlineData("civilian-zero")]
    public void Existing_source_refusals_and_civilian_zero_keep_all_original_assertions(string sample)
    {
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        var boundary = new WarpSourceBoundaryTests();
        switch (sample)
        {
            case "metadata-range":
                boundary.Complete_metadata_refuses_inactive_before_invalid_explicit_source("rangeAttributeID");
                break;
            case "unit-1350":
                boundary.Exact_explicit_units_are_checked_before_inactive_and_value(1350);
                break;
            case "missing-1470":
                boundary.Missing_explicit_sources_never_use_real_declared_defaults_for_Validate(1470);
                break;
            case "civilian-zero": boundary.Legal_civilian_zero_never_invents_a_direct_skill_requirement(); break;
            default: throw new ArgumentOutOfRangeException(nameof(sample));
        }
        output.WriteLine($"T191_CAPTURE process={Environment.ProcessId}; sample={sample}; "
            + $"runtime_before={before}; runtime_after={Bytes(runtime)}");
    }

    [Theory]
    [InlineData("unit", 6)] [InlineData("unit", 73)] [InlineData("unit", 54)]
    [InlineData("unit", 105)] [InlineData("unit", 1470)]
    [InlineData("missing", 6)] [InlineData("missing", 54)] [InlineData("missing", 73)]
    [InlineData("missing", 105)] [InlineData("missing", 1350)]
    public void Remaining_original_unit_and_missing_sources_keep_all_assertions(string kind, int attribute)
    {
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        var boundary = new WarpSourceBoundaryTests();
        if (kind == "unit")
            boundary.Exact_explicit_units_are_checked_before_inactive_and_value(attribute);
        else if (kind == "missing")
            boundary.Missing_explicit_sources_never_use_real_declared_defaults_for_Validate(attribute);
        else throw new ArgumentOutOfRangeException(nameof(kind));
        output.WriteLine($"T191_CAPTURE process={Environment.ProcessId}; sample={kind}-{attribute}; "
            + $"runtime_before={before}; runtime_after={Bytes(runtime)}");
    }

    [Theory]
    [InlineData(6, -1)] [InlineData(73, 0)] [InlineData(54, -1)] [InlineData(105, -1)]
    public void Remaining_original_negative_sources_keep_all_assertions(int attribute, double value)
    {
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        new WarpSourceBoundaryTests().Original_negative_and_zero_activation_gate_keeps_exact_layered_errors(
            attribute, value);
        output.WriteLine($"T191_CAPTURE process={Environment.ProcessId}; sample=value-{attribute}; "
            + $"runtime_before={before}; runtime_after={Bytes(runtime)}");
    }

    [Theory]
    [InlineData("name")] [InlineData("effectCategoryID")] [InlineData("durationAttributeID")]
    [InlineData("dischargeAttributeID")] [InlineData("distribution")] [InlineData("rangeChance")]
    public void Six_remaining_original_metadata_sources_keep_all_assertions(string field)
    {
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        new WarpSourceBoundaryTests().Complete_metadata_refuses_inactive_before_invalid_explicit_source(field);
        output.WriteLine($"T191_CAPTURE process={Environment.ProcessId}; sample=metadata-{field}; "
            + $"runtime_before={before}; runtime_after={Bytes(runtime)}");
    }

    [Theory]
    [InlineData("electronicChance", "0b3b41c34389d11e52410ccdeca8721ff54dd2a4666811011a4ae30f9dfbba0f")]
    [InlineData("propulsionChance", "b03cc9a253e6266b8d8d75eebcf783f0655c25e9288eba836ce307fd1adde553")]
    [InlineData("disallowAutoRepeat", "9e097be360ca890c435ccdf1290e8aef5cdfbb1e55d0be913080d66b4cfa046a")]
    [InlineData("isAssistance", "fe02d2913150d24e9e917a115959602db91eb449acf8c54281dcae565f9c920d")]
    [InlineData("isWarpSafe", "758d22c9830da08cc1107bde77a899851e0a4a4177b3dedf0f7bb2d12221fe7f")]
    [InlineData("isOffensive", "c53851f02448c52040ec86f4126bf332b8b419b64354c733ae5a541b9b785d17")]
    public void First_six_unclosed_metadata_sources_keep_all_original_assertions(string field, string expectedKey)
    {
        var files = new StaticDataFixture();
        PropulsionFixture.Mutate(files, "dogmaEffects", 5934, row => row[field] = field != "isOffensive");
        PropulsionFixture.Value(files, 447, 1350, 0);
        files.Seal();
        Assert.Equal(expectedKey, WarpSourceStorage.SealedContentKey(files));
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        new WarpSourceBoundaryTests().Complete_metadata_refuses_inactive_before_invalid_explicit_source(field);
        output.WriteLine($"T191_CAPTURE process={Environment.ProcessId}; sample=metadata-{field}; "
            + $"sealed_key={expectedKey}; runtime_before={before}; runtime_after={Bytes(runtime)}");
    }

    [Theory]
    [InlineData("falloffAttributeID", "899f0692a58323020d9c96b2949e8da109f5135708fd1d8a0ba8290a1b7d88da")]
    [InlineData("resistanceAttributeID", "822465901aa583abf10bde710c2ec8e1f41ec482e0bc3f4369dab745a9133b82")]
    [InlineData("fittingUsageChanceAttributeID", "07e5b3704d3096c488f43b681aabdaccc14e5454013be7e33e44f5d4b41b63bd")]
    [InlineData("group", "14cb8c08681b3630caa963a0306028a1cedd7c8bf5f909601a4289655a1cecd6")]
    [InlineData("direct-skill", "2a25a061f091731cb4dc4db86a076203f0b97aa0ed81fab92d9a023d18320655")]
    public void Last_five_unclosed_metadata_sources_keep_all_original_assertions(string field, string expectedKey)
    {
        var files = new StaticDataFixture();
        if (field == "group") PropulsionFixture.Mutate(files, "types", 447, row => row["groupID"] = 208);
        else if (field == "direct-skill") PropulsionFixture.Mutate(files, "typeDogma", 447, row =>
        {
            var attributes = row["dogmaAttributes"]!.AsArray();
            for (var i = attributes.Count - 1; i >= 0; i--)
                if (attributes[i]!["attributeID"]!.GetValue<int>() is 182 or 183 or 184 or 1285 or 1289 or 1290
                    or 277 or 278 or 279 or 1286 or 1287 or 1288) attributes.RemoveAt(i);
        });
        else PropulsionFixture.Mutate(files, "dogmaEffects", 5934, row => row[field] = 105);
        PropulsionFixture.Value(files, 447, 1350, 0);
        files.Seal();
        Assert.Equal(expectedKey, WarpSourceStorage.SealedContentKey(files));
        var runtime = Path.Combine(StaticDataFixture.Root, "docs/requests/T191/testing/runtime");
        var before = Bytes(runtime);
        new WarpSourceBoundaryTests().Complete_metadata_refuses_inactive_before_invalid_explicit_source(field);
        output.WriteLine($"T191_CAPTURE process={Environment.ProcessId}; sample=metadata-{field}; "
            + $"sealed_key={expectedKey}; runtime_before={before}; runtime_after={Bytes(runtime)}");
    }

    private static long Bytes(string directory)
        => Directory.Exists(directory)
            ? new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
}
