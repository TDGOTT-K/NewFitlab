using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary;

[Collection("T119Files")]
public sealed class OrdinaryDataTests
{
    [Theory]
    [InlineData("binding", "Identity")] [InlineData("manifest", "Identity")]
    [InlineData("bytes", "FileIntegrity")] [InlineData("json", "Json")]
    [InlineData("conflict", "RecordConflict")]
    public async Task Full_data_error_bytes_and_original_other_source_survive_both_real_commands(
        string kind, string category)
    {
        var data = InstanceFixture.Control(); var path = StaticDataFixture.MainPath("types");
        if (kind == "json") { data.Set("types", "{broken\n"); data.Seal(); }
        if (kind == "conflict")
        {
            var row = data.Row("types", 1); row["name"]!["en"] = "Conflicting name";
            data.Set("types", Encoding.UTF8.GetString(data.Content[path]) + row.ToJsonString() + "\n"); data.Seal();
        }
        using var files = OrdinaryFileChecks.Create(data, [], []);
        var binding = data.Binding; var manifest = data.ManifestBytes; var supplied = data.Files;
        if (kind == "binding") { binding = binding with { SourceCommit = "untrusted" }; files.Binding(binding); }
        if (kind == "manifest")
        {
            var node = JsonNode.Parse(manifest)!; node["buildNumber"] = 123;
            manifest = InstanceFixture.Bytes(node); File.WriteAllBytes(files.ManifestPath, manifest);
        }
        if (kind == "bytes")
        {
            var bytes = data.Content[path].Concat(new byte[] { 32 }).ToArray();
            File.WriteAllBytes(Path.Combine(files.DataRoot, path), bytes);
            supplied = supplied.Select(f => f.Path == path ? new EveStaticDataFile(path, bytes) : f).ToList();
        }
        var expected = EveStaticDataAdmission.Compile(manifest, supplied, binding).Error!;
        Assert.Equal(category, expected.Category.ToString());
        var actual = OrdinaryFileChecks.ErrorParity(files, 4, "Data", category);
        using var doc = JsonDocument.Parse(actual.Output); var error = doc.RootElement.GetProperty("error");
        Assert.Equal(expected.Path, error.GetProperty("path").GetString());
        Assert.Equal(expected.Line, error.GetProperty("line").GetInt32());
        Assert.Equal(expected.Field, error.GetProperty("field").GetString());
        Assert.Equal(expected.Detail, error.GetProperty("detail").GetString());
        Assert.Equal(expected.Id, error.GetProperty("id").ValueKind == JsonValueKind.Null
            ? null : (int?)error.GetProperty("id").GetInt32());
        if (expected.OtherSource is { } source)
        {
            var other = error.GetProperty("otherSource"); var file = other.GetProperty("file");
            Assert.Equal(source.Line, other.GetProperty("line").GetInt32());
            Assert.Equal(source.RawLine, other.GetProperty("rawLine").GetString());
            Assert.Equal(source.Raw.GetRawText(), other.GetProperty("raw").GetRawText());
            Assert.Equal(source.File.Path, file.GetProperty("path").GetString());
            Assert.Equal(source.File.Bytes, file.GetProperty("bytes").GetInt32());
            Assert.Equal(source.File.Sha256, file.GetProperty("sha256").GetString());
            Assert.Equal(source.File.GitBlob, file.GetProperty("gitBlob").GetString());
        }
        else Assert.Equal(JsonValueKind.Null, error.GetProperty("otherSource").ValueKind);
        var before = files.Snapshot();
        foreach (var explain in new[] { false, true })
        {
            var process = await FileFixture.Process(OrdinaryFileChecks.Arguments(files, explain));
            Assert.Equal(actual.ExitCode, process.ExitCode); Assert.Equal(actual.Output, process.Output);
        }
        files.Unchanged(before);
    }

    [Fact]
    public async Task Binding_manifest_full_files_data_request_queries_loading_priority_is_shared()
    {
        var data = InstanceFixture.Control(); using var files = OrdinaryFileChecks.Create(data, [], []);
        File.Delete(files.ManifestPath); FileFixture.Text(files.BindingPath, "{}");
        OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", "Schema");
        files.Binding(data.Binding); OrdinaryFileChecks.ErrorParity(files, 3, "File", "Io");
        File.WriteAllBytes(files.ManifestPath, data.ManifestBytes);
        var missing = Path.GetFullPath(Path.Combine(files.DataRoot, data.Content.Keys.First()));
        var original = File.ReadAllBytes(missing); File.Delete(missing);
        File.Delete(files.RequestPath); FileFixture.Text(files.QueriesPath, "{broken");
        var absent = OrdinaryFileChecks.ErrorParity(files, 3, "File", "Io");
        using var json = JsonDocument.Parse(absent.Output);
        Assert.Equal(missing, json.RootElement.GetProperty("error").GetProperty("path").GetString());
        foreach (var explain in new[] { false, true })
        {
            var process = await FileFixture.Process(OrdinaryFileChecks.Arguments(files, explain));
            Assert.Equal(3, process.ExitCode); Assert.Equal(absent.Output, process.Output);
        }
        File.WriteAllBytes(missing, original); files.Binding(data.Binding with { BuildNumber = 0 });
        OrdinaryFileChecks.ErrorParity(files, 4, "Data", "Identity");
        files.Binding(data.Binding); var request = OrdinaryFileChecks.ErrorParity(files, 3, "File", "Io");
        using var requestJson = JsonDocument.Parse(request.Output);
        Assert.Equal(files.RequestPath, requestJson.RootElement.GetProperty("error").GetProperty("path").GetString());
        File.WriteAllBytes(files.RequestPath, []); OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", "Json");
    }
}
