using System.Diagnostics;
using NEngine.Data;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StaticPreparationTests
{
    [Fact]
    public void PreflightPreservesAValidOverrideAndImportDisablesTheSharedCompiler()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
        var start = new ProcessStartInfo("pwsh")
        {
            WorkingDirectory = root.FullName, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true,
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("""
            $ErrorActionPreference='Stop'
            . ./tools/prepare-static.ps1
            $script:validations=0
            function FakeDotnet {
              if ($args[0] -ne 'build') { $script:validations++ }
              $global:LASTEXITCODE=0
            }
            function Import-PinnedStaticData { throw 'A valid override must not import or download.' }
            $env:NENGINE_STATIC='valid-external-library.bin'
            Initialize-StaticData $PWD FakeDotnet
            if ($script:validations -ne 1 -or $env:NENGINE_STATIC -ne 'valid-external-library.bin') { exit 1 }
            # Functions consume --; check the MSBuild option before the importer verb seen by this mock.
            . ./tools/prepare-static.ps1
            $env:GITHUB_ACTIONS=''
            $env:NENGINE_SDE_ZIP="$PWD/global.json"
            function Get-FileHash { @{ Hash=(Get-Content data/source-lock.json -Raw | ConvertFrom-Json).sha256 } }
            function Copy-Item { }
            function ImportDotnet {
              if ($args[0] -ne 'run' -or $args.IndexOf('-p:UseSharedCompilation=false') -lt 1 -or
                $args.IndexOf('-p:UseSharedCompilation=false') -ge $args.IndexOf('import')) { throw 'Shared compiler' }
              $global:LASTEXITCODE=0
            }
            Import-PinnedStaticData $PWD ImportDotnet
            """);
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"Child exit code: {process.ExitCode}\nstderr:\n{error}");
        Assert.Empty(error);
    }

    [Theory]
    [InlineData("current", false, 0)]
    [InlineData("current", true, 0)]
    [InlineData("prefix", true, 1)]
    [InlineData("extension", false, 1)]
    [InlineData("format", true, 1)]
    [InlineData("build", false, 1)]
    [InlineData("source", true, 1)]
    [InlineData("missing", true, 1)]
    [InlineData("mutation-prefix", false, 1)]
    [InlineData("mutation-extension", true, 1)]
    [InlineData("variations-prefix", false, 1)]
    [InlineData("variations-extension", true, 1)]
    [InlineData("booster-prefix", false, 1)]
    [InlineData("booster-extension", true, 1)]
    public void ValidatorUsesEngineFormatAndReportsTheSelectedFile(string kind, bool overridden, int exitCode)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
        var scratch = Directory.CreateTempSubdirectory("static-preparation-");
        try
        {
            var file = overridden ? Path.Combine(scratch.FullName, "override.bin")
                : Path.Combine(scratch.FullName, ".cache", "static", "current.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var buffer = new MemoryStream();
            StaticFormat.Write(new StaticTables { Build = 3503375, SourceSha256 = "pinned" }, buffer);
            var bytes = buffer.ToArray();
            if (kind == "prefix") Array.Resize(ref bytes, bytes.Length - 64); // absent traits and later extensions
            if (kind == "extension") bytes[^60] = 99; // traits version, not a table count
            if (kind == "mutation-prefix") Array.Resize(ref bytes, bytes.Length - 36);
            if (kind == "mutation-extension") bytes[^32] = 99;
            if (kind == "variations-prefix") Array.Resize(ref bytes, bytes.Length - 24);
            if (kind == "variations-extension") bytes[^20] = 99;
            if (kind == "booster-prefix") Array.Resize(ref bytes, bytes.Length - 12);
            if (kind == "booster-extension") bytes[^8] = 99;
            if (kind == "format") bytes[4] = 99;
            if (kind == "build") bytes[8] = 99;
            if (kind != "missing") File.WriteAllBytes(file, bytes);
            var dotnet = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!, "dotnet.exe");
            var start = new ProcessStartInfo(dotnet)
            {
                WorkingDirectory = scratch.FullName, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardError = true,
            };
            start.ArgumentList.Add(Path.Combine(root.FullName,
                "tools", "NEngine.DataTool", "bin", "Release", "net10.0", "NEngine.DataTool.dll"));
            start.ArgumentList.Add("validate");
            start.ArgumentList.Add("3503375");
            start.ArgumentList.Add(kind == "source" ? "other" : "pinned");
            start.Environment.Remove(StaticData.PathVariable);
            if (overridden) start.Environment[StaticData.PathVariable] = file;
            using var process = Process.Start(start)!;
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.Equal(exitCode, process.ExitCode);
            if (exitCode == 0) Assert.Empty(error);
            else
            {
                Assert.Contains(file, error);
                Assert.Contains(overridden ? "source: NENGINE_STATIC" : "source: repo default", error);
                Assert.Contains("Re-run import: $env:NENGINE_STATIC=$null;", error);
                Assert.Contains("ne.ps1", error);
                Assert.DoesNotContain("Unhandled exception", error);
            }
        }
        finally { scratch.Delete(recursive: true); }
    }
}
