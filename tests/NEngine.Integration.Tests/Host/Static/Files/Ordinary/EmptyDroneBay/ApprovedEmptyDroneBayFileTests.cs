using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary.EmptyDroneBay;

[Collection("T119Files")]
public sealed class ApprovedEmptyDroneBayFileTests
{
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
    public void Both_actual_file_entrances_match_approved_semantics_then_complete_host_bytes(string id)
    {
        var fixture = new ApprovedEmptyDroneBayFixture(id);
        var host = fixture.Overflow ? null : ApprovedEmptyDroneBayChecks.Run(fixture);
        using var files = OrdinaryFileChecks.Create(fixture.Files, fixture.Input, DefaultBayChecks.Users);
        var before = files.Snapshot();
        foreach (var explain in new[] { false, true })
        {
            if (fixture.Overflow)
                ApprovedEmptyDroneBayChecks.Overflow(fixture, () => OrdinaryFileChecks.Run(files, explain),
                    explain ? "Compile" : "Analyze");
            else
            {
                var actual = OrdinaryFileChecks.Run(files, explain);
                OrdinaryFileChecks.CheckBytes(actual, host!, explain);
                Assert.Equal(DefaultBayChecks.Bytes(host!, explain), actual.Output);
            }
            files.Unchanged(before);
        }
    }
}
