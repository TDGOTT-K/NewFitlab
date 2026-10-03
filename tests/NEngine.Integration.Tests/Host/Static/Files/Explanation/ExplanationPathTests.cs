using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Static.Files;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Explanation;

[Collection("T119Files")]
public sealed class ExplanationPathTests(FileControlFixture fixture)
{
    [Theory]
    [InlineData("/absolute/file")]
    [InlineData("../escape")]
    [InlineData("a/../escape")]
    [InlineData("C:/absolute/file")]
    [InlineData("C:drive-relative")]
    [InlineData("a/file:stream")]
    [InlineData("a\\file")]
    [InlineData("")]
    [InlineData("a//file")]
    [InlineData("./file")]
    [InlineData("a/./file")]
    [InlineData("a./file")]
    [InlineData("a /file")]
    [InlineData("a/file.")]
    [InlineData("a/file ")]
    [InlineData("CON.json")]
    [InlineData("a/NUL")]
    [InlineData("a/LPT1.txt")]
    [InlineData("a/*")]
    public void Unsafe_data_paths_preserve_original_rejection(string path)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var manifest = JsonNode.Parse(fixture.Data.ManifestBytes)!;
        manifest["files"]![0]!["path"] = path;
        File.WriteAllBytes(files.ManifestPath, InstanceFixture.Bytes(manifest));
        var before = files.Snapshot();
        var result = ExplanationFilesAssertions.Parity(files, 3, "File", "Path");
        using var json = JsonDocument.Parse(result.Output);
        Assert.Equal(path, json.RootElement.GetProperty("error").GetProperty("path").GetString());
        files.Unchanged(before);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Every_required_path_keeps_argument_and_io_error_bytes(int index)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var names = new[] { "manifest", "data-root", "binding", "request", "queries" };
        var paths = new[] { files.ManifestPath, files.DataRoot, files.BindingPath,
            files.RequestPath, files.QueriesPath };
        paths[index] = " ";
        var argument = ExplanationFilesAssertions.Parity(paths, 2, "Argument", "Argument");
        Assert.Equal(EveNativeStaticFiles.RejectArguments(names[index], "Required explicit path.").Output,
            argument.Output);
        paths[index] = Path.Combine(files.DirectoryPath, "missing");
        var before = files.Snapshot();
        var io = ExplanationFilesAssertions.Parity(paths, 3, "File", "Io");
        using var doc = JsonDocument.Parse(io.Output);
        Assert.Equal(paths[index], doc.RootElement.GetProperty("error").GetProperty("path").GetString());
        files.Unchanged(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Actual_new_cli_rejects_junction_nodes_and_linked_roots(bool linkedRoot)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var link = linkedRoot ? Path.Combine(files.DirectoryPath, "linked-root")
            : Path.Combine(files.DataRoot, "tests");
        var target = linkedRoot ? files.DataRoot : Path.Combine(files.DirectoryPath, "outside-data-root");
        if (!linkedRoot) Directory.Move(link, target);
        await Link(link, target);
        try
        {
            Assert.True((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0);
            var before = files.Snapshot();
            var args = ExplanationFilesAssertions.Arguments(files);
            if (linkedRoot) args[4] = link;
            var paths = new[] { files.ManifestPath, args[4], files.BindingPath, files.RequestPath, files.QueriesPath };
            var expected = ExplanationFilesAssertions.Parity(paths, 3, "File", "Path");
            var process = await FileFixture.Process(args);
            Assert.Equal(expected.ExitCode, process.ExitCode); Assert.Equal(expected.Output, process.Output);
            using var doc = JsonDocument.Parse(process.Output);
            Assert.Equal(link, doc.RootElement.GetProperty("error").GetProperty("path").GetString());
            if (linkedRoot)
            {
                paths[1] = link + Path.DirectorySeparatorChar;
                Assert.Equal(expected.Output, ExplanationFilesAssertions.Parity(paths, 3, "File", "Path").Output);
            }
            files.Unchanged(before);
        }
        finally { Directory.Delete(link); }
    }

    private static async Task Link(string link, string target)
    {
        if (!OperatingSystem.IsWindows()) { Directory.CreateSymbolicLink(link, target); return; }
        var start = new ProcessStartInfo("cmd.exe")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in new[] { "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(argument);
        using var process = System.Diagnostics.Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(timeout.Token);
        Assert.True(process.ExitCode == 0, "Actual junction creation failed: " + await stdout + await stderr);
    }
}
