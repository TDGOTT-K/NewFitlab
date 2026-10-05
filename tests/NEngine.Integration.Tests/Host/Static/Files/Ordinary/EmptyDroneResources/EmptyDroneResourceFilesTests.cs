using Xunit;
using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary.EmptyDroneResources;

[Collection("T119Files")]
public sealed class EmptyDroneResourceFilesTests
{
    [Theory]
    [InlineData("natural")] [InlineData("skip")]
    [InlineData("count-negative")] [InlineData("bandwidth-negative")] [InlineData("tail")]
    public void Both_five_path_modes_preserve_scope5_semantics_exact_host_bytes_and_unchanged_inputs(string name)
    {
        var (data, input) = EmptyDroneFileChecks.Input(name);
        var run = EmptyDroneFileChecks.Semantics(data, input, name);
        using var files = OrdinaryFileChecks.Create(data, input, EmptyDroneHostChecks.Users);
        EmptyDroneFileChecks.Control(files);
        var before = files.Snapshot();
        foreach (var explain in new[] { false, true })
        {
            var actual = OrdinaryFileChecks.Run(files, explain);
            OrdinaryFileChecks.CheckBytes(actual, run, explain);
            Assert.Equal(name is "natural" or "skip" ? 0 : 1, actual.ExitCode);
        }
        files.Unchanged(before);
    }
}
