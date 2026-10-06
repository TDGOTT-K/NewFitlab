using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference.Consumer;

public sealed class EmptyDroneBayReferenceTests
{
    [Fact]
    public void Published_reference_keeps_all_members_original_approval_and_historical_runtime()
    {
        ApprovedBayBundle.Verify();
        ApprovedBayReplay.VerifyArtifactIndex(Path.Combine(ApprovedBayBundle.Root, "observations"));
        Assert.Equal(new[] { "count-intmax", "count-intmax-plus-one", "count-over-final-negative",
                "final-minus-zero", "final-negative", "final-zero", "natural", "original", "range-over",
                "range-upper" },
            Directory.GetDirectories(Path.Combine(ApprovedBayBundle.Root, "observations/cases"))
                .Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("natural")]
    [InlineData("range-upper")]
    [InlineData("range-over")]
    [InlineData("count-intmax")]
    [InlineData("count-intmax-plus-one")]
    [InlineData("final-zero")]
    [InlineData("final-minus-zero")]
    [InlineData("final-negative")]
    [InlineData("count-over-final-negative")]
    public void Independent_dual_public_replay_keeps_every_field_source_store_and_original_byte(string id)
        => ApprovedBayReplay.Run(id);
}
