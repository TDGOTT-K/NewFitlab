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

    private static long Bytes(string directory)
        => Directory.Exists(directory)
            ? new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
}
