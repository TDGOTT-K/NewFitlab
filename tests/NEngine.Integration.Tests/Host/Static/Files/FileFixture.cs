using System.Diagnostics;
using System.Text;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Files;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Output;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files;

internal sealed record FileProcessResult(int ExitCode, byte[] Output);

[CollectionDefinition("T119Files")]
public sealed class FileTestCollection : ICollectionFixture<FileControlFixture> { }

public sealed class FileControlFixture
{
    internal StaticDataFixture Data { get; } = InstanceFixture.Control();
}

internal sealed class FileFixture : IDisposable
{
    internal string DirectoryPath { get; } = Path.Combine(StaticDataFixture.Root, "artifacts", "T119",
        Guid.NewGuid().ToString("N"));
    internal string ManifestPath => Path.Combine(DirectoryPath, "manifest.json");
    internal string DataRoot => Path.Combine(DirectoryPath, "files");
    internal string BindingPath => Path.Combine(DirectoryPath, "binding.json");
    internal string RequestPath => Path.Combine(DirectoryPath, "request.json");
    internal string QueriesPath => Path.Combine(DirectoryPath, "queries.json");

    internal FileFixture(StaticDataFixture data, byte[] request,
        IReadOnlyList<EveNativeEffectSelection> selections, IReadOnlyList<StaticAttributeQuery> queries)
    {
        Directory.CreateDirectory(DirectoryPath);
        File.WriteAllBytes(ManifestPath, data.ManifestBytes);
        foreach (var (path, bytes) in data.Content)
        {
            var target = Path.Combine(DataRoot, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
        Binding(data.Binding);
        File.WriteAllBytes(RequestPath, request);
        Queries(selections, queries);
    }

    internal void Binding(EveStaticDataBinding binding) => File.WriteAllBytes(BindingPath,
        JsonSerializer.SerializeToUtf8Bytes(binding, new JsonSerializerOptions
        { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

    internal void Queries(IReadOnlyList<EveNativeEffectSelection> selections,
        IReadOnlyList<StaticAttributeQuery> queries) => File.WriteAllBytes(QueriesPath,
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            selections = selections.Select(s => new { sourceId = s.SourceId, effectId = s.EffectId }),
            queries = queries.Select(q => new
            { itemId = q.ItemId, attributeId = q.AttributeId, allowDeclaredDefault = q.AllowDeclaredDefault })
        }));

    internal string[] Arguments => ["native-static", "--manifest", ManifestPath, "--data-root", DataRoot,
        "--binding", BindingPath, "--request", RequestPath, "--queries", QueriesPath];

    internal Dictionary<string, byte[]> Snapshot() => Directory.GetFiles(DirectoryPath, "*",
        SearchOption.AllDirectories).ToDictionary(p => p, File.ReadAllBytes, StringComparer.Ordinal);

    internal void Unchanged(Dictionary<string, byte[]> before)
    {
        var after = Snapshot();
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        foreach (var (path, bytes) in before) Assert.Equal(bytes, after[path]);
    }

    internal EveNativeStaticFileResult Run() => EveNativeStaticFiles.Run(ManifestPath, DataRoot,
        BindingPath, RequestPath, QueriesPath);

    internal static void Output(EveNativeStaticResult expected, int code, byte[] bytes)
    {
        using var projected = OutputAssertions.Check(expected);
        Assert.Equal(EveNativeStaticOutput.Serialize(expected), bytes);
        using var received = JsonDocument.Parse(bytes);
        Assert.Equal(projected.RootElement.GetRawText(), received.RootElement.GetRawText());
        var success = expected.State == EveNativeStaticState.Evaluated
            && expected.Evaluation!.Results.All(r => r.Status == StaticQueryStatus.Success);
        Assert.Equal(success ? 0 : 1, code);
    }

    internal static JsonDocument Error(EveNativeStaticFileResult result, int code, string stage, string category)
        => Error(result.ExitCode, result.Output, code, stage, category);

    internal static JsonDocument Error(FileProcessResult result, int code, string stage, string category)
        => Error(result.ExitCode, result.Output, code, stage, category);

    private static JsonDocument Error(int actualCode, byte[] output, int code, string stage, string category)
    {
        Assert.Equal(code, actualCode);
        var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        Assert.Equal(new[] { "format", "stage", "error" }, root.EnumerateObject().Select(p => p.Name));
        Assert.Equal("native-static-file-error-v1", root.GetProperty("format").GetString());
        Assert.Equal(stage, root.GetProperty("stage").GetString());
        var error = root.GetProperty("error");
        Assert.Equal(new[] { "category", "path", "line", "bytePosition", "field", "id", "detail", "otherSource" },
            error.EnumerateObject().Select(p => p.Name));
        Assert.Equal(category, error.GetProperty("category").GetString());
        if (category != "Json") Assert.Equal(JsonValueKind.Null, error.GetProperty("bytePosition").ValueKind);
        Assert.NotEmpty(error.GetProperty("detail").GetString()!);
        return document;
    }

    internal static async Task<FileProcessResult> Process(params string[] arguments)
    {
        var sdk = Assert.IsType<string>(Environment.GetEnvironmentVariable("DOTNET_ROOT"));
        var executable = Path.Combine(sdk, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        var dll = Path.Combine(StaticDataFixture.Root, "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll");
        Assert.True(File.Exists(executable)); Assert.True(File.Exists(dll));
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            CreateNoWindow = true, WorkingDirectory = StaticDataFixture.Root
        };
        start.ArgumentList.Add(dll);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = System.Diagnostics.Process.Start(start)!;
        using var stdout = new MemoryStream();
        var copy = process.StandardOutput.BaseStream.CopyToAsync(stdout);
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(true); throw; }
        await copy;
        Assert.Equal("", await stderr);
        return new(process.ExitCode, stdout.ToArray());
    }

    internal static void Text(string path, string text) => File.WriteAllBytes(path, Encoding.UTF8.GetBytes(text));

    public void Dispose() => Directory.Delete(DirectoryPath, true);
}
