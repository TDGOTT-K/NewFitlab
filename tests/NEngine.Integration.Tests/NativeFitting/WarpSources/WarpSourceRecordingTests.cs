using NEngine.Integration.Tests.EveStaticData;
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

    private static long Bytes(string directory)
        => Directory.Exists(directory)
            ? new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
}
