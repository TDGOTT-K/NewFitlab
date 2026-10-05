using System.Text.Json;
using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files.Ordinary;
using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Ordinary.EmptyDroneBay;

[Collection("T119Files")]
public sealed class EmptyDroneBayCliTests
{
    [Theory]
    [InlineData("natural")] [InlineData("range-upper")] [InlineData("range-over")]
    [InlineData("count-intmax")] [InlineData("final-zero")] [InlineData("final-minus-zero")]
    [InlineData("final-negative")] [InlineData("count-over-final-negative")]
    [InlineData("count-negative")] [InlineData("bandwidth-negative")]
    [InlineData("tail")] [InlineData("skip")] [InlineData("negative-zero")]
    public async Task Both_real_commands_preserve_contract_bay_full_host_bytes_exit_and_inputs(string name)
    {
        var (data, input) = DefaultBayChecks.Input(name);
        var host = DefaultBayChecks.Run(data, input, name);
        using var files = OrdinaryFileChecks.Create(data, input, DefaultBayChecks.Users);
        var before = files.Snapshot();
        foreach (var explain in new[] { false, true })
        {
            var actual = await EmptyDroneBayProcess.Run(name + (explain ? "-explain" : "-value"),
                OrdinaryFileChecks.Arguments(files, explain));
            Assert.Equal("", actual.Error);
            OrdinaryFileChecks.CheckBytes(actual.ExitCode, actual.Output, host, explain);
            Assert.Equal(DefaultBayChecks.Bytes(host, explain), actual.Output);
            files.Unchanged(before);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Real_cli_arithmetic_overflow_is_nonzero_without_success_stdout_and_preserves_stderr(bool explain)
    {
        var (data, input) = DefaultBayChecks.Input("count-intmax-plus-one");
        using var files = OrdinaryFileChecks.Create(data, input, DefaultBayChecks.Users);
        var before = files.Snapshot();
        var result = await EmptyDroneBayProcess.Run(explain ? "overflow-explain" : "overflow-value",
            OrdinaryFileChecks.Arguments(files, explain));
        Assert.NotEqual(0, result.ExitCode);
        Assert.Empty(result.Output);
        // The raw platform-specific exit and stderr are evidence, not a guessed ordinary business error.
        files.Unchanged(before);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Five_explicit_paths_with_spaces_and_non_ascii_keep_scope6_bytes_and_sources(bool explain)
    {
        var (data, input) = DefaultBayChecks.Input("final-minus-zero");
        var host = DefaultBayChecks.Run(data, input, "final-minus-zero");
        using var files = OrdinaryFileChecks.Create(data, input, DefaultBayChecks.Users);
        var directory = Path.Combine(files.DirectoryPath, "普通 机库 inputs"); Directory.CreateDirectory(directory);
        var args = OrdinaryFileChecks.Arguments(files, explain);
        foreach (var index in new[] { 2, 4, 6, 8, 10 })
        {
            var target = Path.Combine(directory, Path.GetFileName(args[index]));
            if (index == 4) Directory.Move(args[index], target); else File.Move(args[index], target);
            args[index] = target;
        }
        var before = files.Snapshot();
        var actual = await EmptyDroneBayProcess.Run("non-ascii-" + explain, args);
        Assert.Equal("", actual.Error); Assert.Equal(0, actual.ExitCode);
        Assert.Equal(DefaultBayChecks.Bytes(host, explain), actual.Output);
        Assert.Equal((byte)'{', actual.Output[0]); Assert.Equal((byte)'}', actual.Output[^1]);
        using var json = JsonDocument.Parse(actual.Output);
        var ordinary = explain ? json.RootElement.GetProperty("result") : json.RootElement;
        Assert.Equal("8000000000000000", ordinary.GetProperty("qualification").GetProperty("droneBay")
            .GetProperty("controlRangeMetersBits").GetString());
        files.Unchanged(before);
    }
}
