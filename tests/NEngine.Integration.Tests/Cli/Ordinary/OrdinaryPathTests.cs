using System.Diagnostics;
using System.Text.Json;
using NEngine.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Files.Ordinary;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;

namespace NEngine.Integration.Tests.Cli.Ordinary;

[Collection("T119Files")]
public sealed class OrdinaryPathTests
{
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public async Task Each_real_command_rejects_actual_root_link_and_inner_junction(bool explain, bool root)
    {
        var data = InstanceFixture.Control(); using var files = OrdinaryFileChecks.Create(data, [], []);
        var link = root ? Path.Combine(files.DirectoryPath, "linked-root") : Path.Combine(files.DataRoot, "tests");
        var target = root ? files.DataRoot : Path.Combine(files.DirectoryPath, "outside-root");
        if (!root) Directory.Move(link, target);
        await Link(link, target);
        try
        {
            Assert.True((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0);
            var before = files.Snapshot();
            var host = OrdinaryFileChecks.Run(files, explain, root ? link : null);
            using var doc = FileFixture.Error(host, 3, "File", "Path");
            Assert.Equal(link, doc.RootElement.GetProperty("error").GetProperty("path").GetString());
            var args = OrdinaryFileChecks.Arguments(files, explain); if (root) args[4] = link;
            var process = await FileFixture.Process(args);
            Assert.Equal(3, process.ExitCode); Assert.Equal(host.Output, process.Output);
            var original = EveNativeStaticFiles.Run(files.ManifestPath, root ? link : files.DataRoot,
                files.BindingPath, files.RequestPath, files.QueriesPath);
            Assert.Equal(original.Output, host.Output);
            if (root)
            {
                var trailing = OrdinaryFileChecks.Run(files, explain, link + Path.DirectorySeparatorChar);
                Assert.Equal(host.Output, trailing.Output);
            }
            files.Unchanged(before);
        }
        finally { Directory.Delete(link); }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Five_explicit_paths_with_spaces_and_non_ascii_keep_exact_output(bool explain)
    {
        var data = WeaponTailFixture.Files(); data.Seal();
        var input = InstanceFixture.Bytes(WeaponTailFixture.Request(1));
        NEngine.Admission.Static.StaticAttributeQuery[] queries = [new("ship", 49), new("ship", 48)];
        using var files = OrdinaryFileChecks.Create(data, input, queries);
        var run = OrdinaryFileChecks.Check(data, input, queries, files);
        var directory = Path.Combine(files.DirectoryPath, "普通 配装 inputs"); Directory.CreateDirectory(directory);
        var args = OrdinaryFileChecks.Arguments(files, explain);
        foreach (var index in new[] { 2, 4, 6, 8, 10 })
        {
            var target = Path.Combine(directory, Path.GetFileName(args[index]));
            if (index == 4) Directory.Move(args[index], target); else File.Move(args[index], target);
            args[index] = target;
        }
        var before = files.Snapshot();
        var process = await FileFixture.Process(args);
        OrdinaryFileChecks.CheckBytes(process.ExitCode, process.Output, run, explain);
        Assert.Equal(0, process.ExitCode); files.Unchanged(before);
    }

    private static async Task Link(string link, string target)
    {
        if (!OperatingSystem.IsWindows()) { Directory.CreateSymbolicLink(link, target); return; }
        var start = new ProcessStartInfo("cmd.exe")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var arg in new[] { "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(arg);
        using var process = System.Diagnostics.Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(timeout.Token);
        Assert.True(process.ExitCode == 0, "Actual junction creation failed: " + await stdout + await stderr);
    }
}
