using NEngine.Integration.Tests.EveStaticData;
using Xunit;
using Xunit.Abstractions;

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

    private static long Bytes(string directory)
        => new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
}
