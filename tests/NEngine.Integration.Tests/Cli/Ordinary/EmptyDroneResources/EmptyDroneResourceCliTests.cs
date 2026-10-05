using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files.Ordinary;
using NEngine.Integration.Tests.Host.Static.Files.Ordinary.EmptyDroneResources;
using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Ordinary.EmptyDroneResources;

[Collection("T119Files")]
public sealed class EmptyDroneResourceCliTests
{
    [Theory]
    [InlineData("natural")] [InlineData("skip")]
    [InlineData("count-negative")] [InlineData("bandwidth-negative")] [InlineData("tail")]
    public async Task Both_real_commands_preserve_scope5_exit_bytes_partial_and_read_only_inputs(string name)
    {
        var (data, input) = EmptyDroneFileChecks.Input(name);
        var run = EmptyDroneFileChecks.Semantics(data, input, name);
        using var files = OrdinaryFileChecks.Create(data, input, EmptyDroneHostChecks.Users);
        EmptyDroneFileChecks.Control(files);
        var before = files.Snapshot();
        foreach (var explain in new[] { false, true })
        {
            var actual = await FileFixture.Process(OrdinaryFileChecks.Arguments(files, explain));
            OrdinaryFileChecks.CheckBytes(actual.ExitCode, actual.Output, run, explain);
            Assert.Equal(name is "natural" or "skip" ? 0 : 1, actual.ExitCode);
        }
        files.Unchanged(before);
    }
}
