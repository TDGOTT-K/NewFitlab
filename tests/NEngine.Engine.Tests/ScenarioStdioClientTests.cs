using System.Diagnostics;
using System.Text;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ScenarioStdioClientTests
{
    [Theory]
    [InlineData(0, 0), InlineData(7, 0), InlineData(7, 131072), InlineData(0, 1)]
    public async Task Disposal_preserves_strict_exit_and_complete_stderr(int exitCode, int length)
    {
        var failure = await Record.ExceptionAsync(async () =>
        {
            await using var client = Child(exitCode, length);
        });
        if (exitCode != 0)
        {
            var assertion = Assert.IsType<Xunit.Sdk.TrueException>(failure);
            Assert.Contains($"Child exit code: {exitCode}\nstderr:\n{Error(length)}", assertion.Message);
        }
        else if (length != 0) Assert.IsType<Xunit.Sdk.EqualException>(failure);
        else Assert.Null(failure);
    }

    [Fact]
    public async Task Quiet_success_does_not_mask_the_original_failure()
    {
        var original = new InvalidOperationException("original caller failure");
        var failure = await Record.ExceptionAsync(async () =>
        {
            await using var client = Child(0, 0);
            throw original;
        });
        Assert.Same(original, failure);
    }

    private static string Error(int length) => length == 0 ? ""
        : $"begin{Environment.NewLine}{new string('x', length)}{Environment.NewLine}tail:λ";

    private static ScenarioStdioClient Child(int exitCode, int length)
    {
        var start = new ProcessStartInfo("pwsh")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8, UseShellExecute = false, CreateNoWindow = true,
        };
        start.ArgumentList.Add("-NoProfile"); start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);"
            + (length == 0 ? "" : "[Console]::Error.Write('begin'+[Environment]::NewLine+"
            + $"('x'*{length})+[Environment]::NewLine+'tail:λ');") + $"exit {exitCode}");
        return new ScenarioStdioClient(Process.Start(start)!);
    }
}
