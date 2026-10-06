using NEngine.Integration.Tests.Host.Static.Files.Ordinary;
using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Ordinary.EmptyDroneBay;

[Collection("T119Files")]
public sealed class ApprovedEmptyDroneBayCliTests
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
    public async Task Both_real_commands_match_approved_semantics_and_bytes_or_preserve_actual_overflow(string id)
    {
        var fixture = new ApprovedEmptyDroneBayFixture(id);
        var host = fixture.Overflow ? null : ApprovedEmptyDroneBayChecks.Run(fixture);
        using var files = OrdinaryFileChecks.Create(fixture.Files, fixture.Input, DefaultBayChecks.Users);
        var before = files.Snapshot();
        foreach (var explain in new[] { false, true })
        {
            var actual = await ApprovedEmptyDroneBayProcess.Run("approved-" + id + (explain ? "-explain" : "-value"),
                OrdinaryFileChecks.Arguments(files, explain));
            if (fixture.Overflow)
            {
                Assert.NotEqual(0, actual.ExitCode); Assert.Empty(actual.Output);
                Assert.Equal("System.OverflowException",
                    fixture.Observed[explain ? "CompileFailure" : "AnalyzeFailure"]!["ThrowType"]!
                        .GetValue<string>());
                // Actual platform exit and raw stderr stay in the new binary observer's own evidence.
            }
            else
            {
                Assert.Empty(actual.Error);
                OrdinaryFileChecks.CheckBytes(actual.ExitCode, actual.Output, host!, explain);
                Assert.Equal(DefaultBayChecks.Bytes(host!, explain), actual.Output);
            }
            files.Unchanged(before);
        }
    }
}
