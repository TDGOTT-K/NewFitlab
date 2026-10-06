using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WarpSources;

public sealed class WarpSourceRecordingTests
{
    [Fact]
    public void Natural447_active_overheated_level2_keeps_all_original_assertions()
        => new WarpSourceTests().Natural_sources_match_full_public_graph_and_bits(447, true, 2);
}
