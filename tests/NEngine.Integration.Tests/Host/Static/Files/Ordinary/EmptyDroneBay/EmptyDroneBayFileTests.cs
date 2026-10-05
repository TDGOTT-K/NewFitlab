using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary.EmptyDroneBay;

[Collection("T119Files")]
public sealed class EmptyDroneBayFileTests
{
    [Theory]
    [InlineData("natural")] [InlineData("range-upper")] [InlineData("range-over")]
    [InlineData("count-intmax")] [InlineData("final-zero")] [InlineData("final-minus-zero")]
    [InlineData("final-negative")] [InlineData("count-over-final-negative")]
    [InlineData("count-negative")] [InlineData("bandwidth-negative")]
    [InlineData("tail")] [InlineData("skip")] [InlineData("negative-zero")]
    public void Both_five_path_entrances_keep_independent_host_semantics_exact_bytes_and_read_only_inputs(string name)
    {
        var (data, input) = DefaultBayChecks.Input(name);
        var host = DefaultBayChecks.Run(data, input, name);
        using var files = OrdinaryFileChecks.Create(data, input, DefaultBayChecks.Users);
        var before = files.Snapshot();
        using (var queries = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(files.QueriesPath)))
            Assert.Equal(new[] { "queries" }, queries.RootElement.EnumerateObject().Select(p => p.Name));
        foreach (var explain in new[] { false, true })
        {
            var actual = OrdinaryFileChecks.Run(files, explain);
            OrdinaryFileChecks.CheckBytes(actual, host, explain);
            Assert.Equal(DefaultBayChecks.Bytes(host, explain), actual.Output);
            files.Unchanged(before);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Checked_overflow_propagates_from_each_five_path_entrance_without_an_output(bool explain)
    {
        var (data, input) = DefaultBayChecks.Input("count-intmax-plus-one");
        using var files = OrdinaryFileChecks.Create(data, input, DefaultBayChecks.Users);
        var before = files.Snapshot();
        var error = Assert.Throws<OverflowException>(() => OrdinaryFileChecks.Run(files, explain));
        Assert.Equal(EmptyDroneBayFixture.OverflowMessage, error.Message);
        files.Unchanged(before);
    }
}
