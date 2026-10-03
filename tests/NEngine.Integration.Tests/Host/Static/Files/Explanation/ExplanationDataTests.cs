using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Explanation;

[Collection("T119Files")]
public sealed class ExplanationDataTests
{
    [Theory]
    [InlineData("binding", "Identity")]
    [InlineData("manifest", "Identity")]
    [InlineData("bytes", "FileIntegrity")]
    [InlineData("record-json", "Json")]
    [InlineData("conflict", "RecordConflict")]
    public async Task Data_errors_keep_original_positions_and_every_other_source_member(string kind, string category)
    {
        var data = InstanceFixture.Control();
        var path = StaticDataFixture.MainPath("types");
        if (kind == "record-json") { data.Set("types", "{broken\n"); data.Seal(); }
        if (kind == "conflict")
        {
            var conflict = data.Row("types", 1); conflict["name"]!["en"] = "Conflicting name";
            data.Set("types", Encoding.UTF8.GetString(data.Content[path]) + conflict.ToJsonString() + "\n");
            data.Seal();
        }
        using var files = new FileFixture(data, [], [], []);
        var binding = data.Binding;
        var manifest = data.ManifestBytes;
        var supplied = data.Files;
        if (kind == "binding") { binding = binding with { SourceCommit = "untrusted" }; files.Binding(binding); }
        if (kind == "manifest")
        {
            var node = JsonNode.Parse(manifest)!; node["buildNumber"] = 123;
            manifest = InstanceFixture.Bytes(node); File.WriteAllBytes(files.ManifestPath, manifest);
        }
        if (kind == "bytes")
        {
            var changed = data.Content[path].Concat(new byte[] { 32 }).ToArray();
            File.WriteAllBytes(Path.Combine(files.DataRoot, path), changed);
            supplied = supplied.Select(f => f.Path == path ? new EveStaticDataFile(path, changed) : f).ToList();
        }
        var expected = EveStaticDataAdmission.Compile(manifest, supplied, binding).Error!;
        Assert.Equal(category, expected.Category.ToString());
        var before = files.Snapshot();
        var actual = ExplanationFilesAssertions.Parity(files, 4, "Data", category);
        using var doc = JsonDocument.Parse(actual.Output);
        var error = doc.RootElement.GetProperty("error");
        Assert.Equal(expected.Path, error.GetProperty("path").GetString());
        Assert.Equal(expected.Line, error.GetProperty("line").GetInt32());
        Assert.Equal(expected.Field, error.GetProperty("field").GetString());
        Assert.Equal(expected.Detail, error.GetProperty("detail").GetString());
        Assert.Equal(expected.Id, error.GetProperty("id").ValueKind == JsonValueKind.Null ? null
            : (int?)error.GetProperty("id").GetInt32());
        if (expected.OtherSource is { } source)
        {
            var other = error.GetProperty("otherSource");
            Assert.Equal(source.Line, other.GetProperty("line").GetInt32());
            Assert.Equal(source.RawLine, other.GetProperty("rawLine").GetString());
            Assert.Equal(source.Raw.GetRawText(), other.GetProperty("raw").GetRawText());
            var file = other.GetProperty("file");
            Assert.Equal(source.File.Path, file.GetProperty("path").GetString());
            Assert.Equal(source.File.Bytes, file.GetProperty("bytes").GetInt32());
            Assert.Equal(source.File.Sha256, file.GetProperty("sha256").GetString());
            Assert.Equal(source.File.GitBlob, file.GetProperty("gitBlob").GetString());
        }
        else Assert.Equal(JsonValueKind.Null, error.GetProperty("otherSource").ValueKind);
        if (kind == "conflict") Assert.NotNull(expected.OtherSource);
        if (kind == "binding")
        {
            var process = await FileFixture.Process(ExplanationFilesAssertions.Arguments(files));
            Assert.Equal(actual.ExitCode, process.ExitCode); Assert.Equal(actual.Output, process.Output);
        }
        files.Unchanged(before);
    }
}
