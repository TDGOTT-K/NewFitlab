using System.Diagnostics;
using System.Text.Json;
using NEngine.Host.Static.Files;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files;

[Collection("T119Files")]
public sealed class FilePathTests(FileControlFixture fixture)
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
    public void Manifest_paths_cannot_use_root_escape_stream_or_alias(string path)
    {
        var data = fixture.Data;
        var manifest = System.Text.Json.Nodes.JsonNode.Parse(data.ManifestBytes)!;
        manifest["files"]![0]!["path"] = path;
        // Only IO extraction is needed: unsafe paths must be rejected before T113 identity processing.
        using var files = new FileFixture(data, [], [], []);
        File.WriteAllBytes(files.ManifestPath, InstanceFixture.Bytes(manifest));
        var before = files.Snapshot();
        using var error = FileFixture.Error(files.Run(), 3, "File", "Path");
        Assert.Equal(path, error.RootElement.GetProperty("error").GetProperty("path").GetString());
        files.Unchanged(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Real_junction_or_symlink_escape_and_linked_root_are_rejected(bool linkedRoot)
    {
        var data = fixture.Data;
        using var files = new FileFixture(data, [], [], []);
        string link;
        string target;
        if (linkedRoot)
        {
            link = Path.Combine(files.DirectoryPath, "linked-root"); target = files.DataRoot;
        }
        else
        {
            link = Path.Combine(files.DataRoot, "tests");
            target = Path.Combine(files.DirectoryPath, "outside-data-root");
            Directory.Move(link, target);
        }
        await Link(link, target);
        try
        {
            Assert.True((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0);
            var before = files.Snapshot();
            var args = files.Arguments;
            if (linkedRoot) args[4] = link;
            var host = EveNativeStaticFiles.Run(files.ManifestPath, linkedRoot ? link : files.DataRoot,
                files.BindingPath, files.RequestPath, files.QueriesPath);
            using var error = FileFixture.Error(host, 3, "File", "Path");
            Assert.Equal(link, error.RootElement.GetProperty("error").GetProperty("path").GetString());
            var process = await FileFixture.Process(args);
            Assert.Equal(3, process.ExitCode); Assert.Equal(host.Output, process.Output);
            if (linkedRoot)
            {
                using var trailing = FileFixture.Error(EveNativeStaticFiles.Run(files.ManifestPath,
                    link + Path.DirectorySeparatorChar, files.BindingPath, files.RequestPath, files.QueriesPath),
                    3, "File", "Path");
                Assert.Equal(link, trailing.RootElement.GetProperty("error").GetProperty("path").GetString());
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
        foreach (var arg in new[] { "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(arg);
        using var process = System.Diagnostics.Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(timeout.Token);
        Assert.True(process.ExitCode == 0, "Actual junction creation failed: " + await stdout + await stderr);
    }

    [Theory]
    [InlineData("manifest")]
    [InlineData("data-root")]
    [InlineData("binding")]
    [InlineData("request")]
    [InlineData("queries")]
    public void Missing_explicit_path_and_missing_local_file_are_distinct(string field)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var names = new[] { "manifest", "data-root", "binding", "request", "queries" };
        var paths = new[] { files.ManifestPath, files.DataRoot, files.BindingPath,
            files.RequestPath, files.QueriesPath };
        var index = Array.IndexOf(names, field);
        paths[index] = " ";
        var rejected = EveNativeStaticFiles.Run(paths[0], paths[1], paths[2], paths[3], paths[4]);
        using var argument = FileFixture.Error(rejected,
            2, "Argument", "Argument");
        Assert.Equal(field, argument.RootElement.GetProperty("error").GetProperty("field").GetString());
        paths[index] = Path.Combine(files.DirectoryPath, "missing");
        var missing = EveNativeStaticFiles.Run(paths[0], paths[1], paths[2], paths[3], paths[4]);
        using var io = FileFixture.Error(missing,
            3, "File", "Io");
        Assert.Equal(paths[index], io.RootElement.GetProperty("error").GetProperty("path").GetString());
    }
}
