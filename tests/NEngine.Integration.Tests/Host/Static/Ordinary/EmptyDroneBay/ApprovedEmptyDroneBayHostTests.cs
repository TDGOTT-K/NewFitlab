using NEngine.Host.Static;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;

public sealed class ApprovedEmptyDroneBayHostTests
{
    [Fact]
    public void Approved_published_bundle_keeps_all_original_members_and_exact_three_root_identities()
        => ApprovedEmptyDroneBayFixture.AllMembers();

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
    public void Both_real_default_modes_match_approved_bay_prefix_sources_order_and_failure(string id)
    {
        var fixture = new ApprovedEmptyDroneBayFixture(id);
        if (!fixture.Overflow) { ApprovedEmptyDroneBayChecks.Run(fixture); return; }
        var service = new EveNativeStaticService(fixture.Files.Admit());
        ApprovedEmptyDroneBayChecks.Overflow(fixture,
            () => service.EvaluateOrdinary(fixture.Input, DefaultBayChecks.Users), "Analyze");
        ApprovedEmptyDroneBayChecks.Overflow(fixture,
            () => service.ExplainOrdinaryInitialEvaluation(fixture.Input, DefaultBayChecks.Users), "Compile");
    }
}
