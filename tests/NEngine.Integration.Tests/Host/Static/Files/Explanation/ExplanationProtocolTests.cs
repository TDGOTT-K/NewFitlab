using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Explanation;

[Collection("T119Files")]
public sealed class ExplanationProtocolTests(FileControlFixture fixture)
{
    [Theory]
    [InlineData("binding", "{}", "Schema", "$.format")]
    [InlineData("binding", "[]", "Schema", "$")]
    [InlineData("binding", "{\"format\":1}", "Schema", "$.sourceCommit")]
    [InlineData("binding", "{\"unknown\":0}", "Schema", "$.unknown")]
    [InlineData("binding", "{\"format\":\"x\",\"format\":\"y\"}", "DuplicateField", "$.format")]
    [InlineData("queries", "{}", "Schema", "$.selections")]
    [InlineData("queries", "{\"selections\":null,\"queries\":[]}", "Schema", "$.selections")]
    [InlineData("queries", "{\"selections\":[],\"queries\":[],\"unknown\":0}", "Schema", "$.unknown")]
    [InlineData("queries", "{\"selections\":[],\"selections\":[],\"queries\":[]}",
        "DuplicateField", "$.selections")]
    [InlineData("queries", "{\"selections\":[null],\"queries\":[]}", "Schema", "$.selections[0]")]
    [InlineData("queries", "{\"selections\":[{\"sourceId\":\"ship\",\"effectId\":\"1\"}],\"queries\":[]}",
        "Schema", "$.selections[0].effectId")]
    [InlineData("queries", "{\"selections\":[{\"sourceId\":0,\"effectId\":1}],\"queries\":[]}",
        "Schema", "$.selections[0].sourceId")]
    [InlineData("queries", "{\"selections\":[{\"sourceId\":\"s\",\"effectId\":2147483648}],\"queries\":[]}",
        "Schema", "$.selections[0].effectId")]
    [InlineData("queries", "{\"selections\":[],\"queries\":[{\"itemId\":\"s\",\"attributeId\":1}]}",
        "Schema", "$.queries[0].allowDeclaredDefault")]
    [InlineData("queries", "{\"selections\":[],\"queries\":[{\"itemId\":\"s\",\"attributeId\":1,"
        + "\"allowDeclaredDefault\":0}]}", "Schema", "$.queries[0].allowDeclaredDefault")]
    [InlineData("queries", "{\"selections\":[],\"queries\":[{\"itemId\":\"s\",\"itemId\":\"t\","
        + "\"attributeId\":1,\"allowDeclaredDefault\":false}]}", "DuplicateField", "$.queries[0].itemId")]
    [InlineData("queries", "{\"selections\":[],\"queries\":[{\"itemId\":\"s\",\"attributeId\":1,"
        + "\"allowDeclaredDefault\":false,\"extra\":null}]}", "Schema", "$.queries[0].extra")]
    [InlineData("manifest", "{}", "Schema", "$.files")]
    [InlineData("manifest", "{\"files\":[{}]}", "Schema", "$.files[0].path")]
    [InlineData("manifest", "{\"files\":[{\"path\":0}]}", "Schema", "$.files[0].path")]
    public void Strict_protocol_keeps_original_bytes_and_fields(string target, string text,
        string category, string field)
    {
        using var files = new FileFixture(fixture.Data, InstanceFixture.Bytes(InstanceFixture.BasicRequest()), [], []);
        var path = Target(files, target);
        FileFixture.Text(path, text);
        var before = files.Snapshot();
        var result = ExplanationFilesAssertions.Parity(files, 2, "Protocol", category);
        using var doc = JsonDocument.Parse(result.Output);
        var error = doc.RootElement.GetProperty("error");
        Assert.Equal(path, error.GetProperty("path").GetString());
        Assert.Equal(field, error.GetProperty("field").GetString());
        foreach (var name in new[] { "line", "bytePosition", "id", "otherSource" })
            Assert.Equal(JsonValueKind.Null, error.GetProperty(name).ValueKind);
        files.Unchanged(before);
    }

    [Theory]
    [InlineData("format", "123")]
    [InlineData("sourceCommit", "null")]
    [InlineData("buildNumber", "\"3503375\"")]
    [InlineData("buildNumber", "2147483648")]
    [InlineData("officialArchiveSha256", "[]")]
    [InlineData("manifestSha256", "false")]
    public void Independent_binding_rejects_missing_and_wrongly_typed_members(string field, string literal)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var node = JsonNode.Parse(File.ReadAllBytes(files.BindingPath))!.AsObject();
        node[field] = JsonNode.Parse(literal);
        File.WriteAllBytes(files.BindingPath, InstanceFixture.Bytes(node));
        var before = files.Snapshot();
        var wrong = ExplanationFilesAssertions.Parity(files, 2, "Protocol", "Schema");
        using var wrongJson = JsonDocument.Parse(wrong.Output);
        Assert.Equal("$." + field, wrongJson.RootElement.GetProperty("error").GetProperty("field").GetString());
        files.Unchanged(before);
        Assert.True(node.Remove(field)); File.WriteAllBytes(files.BindingPath, InstanceFixture.Bytes(node));
        before = files.Snapshot();
        var missing = ExplanationFilesAssertions.Parity(files, 2, "Protocol", "Schema");
        using var missingJson = JsonDocument.Parse(missing.Output);
        Assert.Equal("$." + field, missingJson.RootElement.GetProperty("error").GetProperty("field").GetString());
        files.Unchanged(before);
    }

    [Theory]
    [InlineData("binding")]
    [InlineData("manifest")]
    [InlineData("queries")]
    public async Task Original_json_coordinates_and_real_process_output_are_preserved(string target)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var path = Target(files, target);
        var raw = Encoding.UTF8.GetBytes("{\n \"broken\": ]}");
        File.WriteAllBytes(path, raw);
        var expected = Assert.ThrowsAny<JsonException>(() => JsonDocument.Parse(raw));
        var before = files.Snapshot();
        var result = ExplanationFilesAssertions.Parity(files, 2, "Protocol", "Json");
        using var doc = JsonDocument.Parse(result.Output);
        var error = doc.RootElement.GetProperty("error");
        Assert.Equal(path, error.GetProperty("path").GetString());
        Assert.Equal(expected.Path, error.GetProperty("field").GetString());
        Assert.Equal(expected.LineNumber, error.GetProperty("line").GetInt64());
        Assert.Equal(expected.BytePositionInLine, error.GetProperty("bytePosition").GetInt64());
        Assert.Equal(expected.Message, error.GetProperty("detail").GetString());
        var process = await FileFixture.Process(ExplanationFilesAssertions.Arguments(files));
        Assert.Equal(result.ExitCode, process.ExitCode); Assert.Equal(result.Output, process.Output);
        files.Unchanged(before);
    }

    [Fact]
    public void Binding_manifest_files_data_request_queries_priority_matches_original_run()
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        File.Delete(files.ManifestPath); FileFixture.Text(files.BindingPath, "{}");
        ExplanationFilesAssertions.Parity(files, 2, "Protocol", "Schema");
        files.Binding(fixture.Data.Binding);
        ExplanationFilesAssertions.Parity(files, 3, "File", "Io");
        File.WriteAllBytes(files.ManifestPath, fixture.Data.ManifestBytes);
        var missing = Path.Combine(files.DataRoot, fixture.Data.Content.Keys.First());
        var bytes = File.ReadAllBytes(missing); File.Delete(missing);
        File.Delete(files.RequestPath); FileFixture.Text(files.QueriesPath, "{bad");
        var missingResult = ExplanationFilesAssertions.Parity(files, 3, "File", "Io");
        using var missingJson = JsonDocument.Parse(missingResult.Output);
        Assert.Equal(Path.GetFullPath(missing), missingJson.RootElement.GetProperty("error")
            .GetProperty("path").GetString());
        File.WriteAllBytes(missing, bytes); files.Binding(fixture.Data.Binding with { BuildNumber = 0 });
        ExplanationFilesAssertions.Parity(files, 4, "Data", "Identity");
        files.Binding(fixture.Data.Binding);
        var request = ExplanationFilesAssertions.Parity(files, 3, "File", "Io");
        using var requestJson = JsonDocument.Parse(request.Output);
        Assert.Equal(files.RequestPath, requestJson.RootElement.GetProperty("error").GetProperty("path").GetString());
        File.WriteAllBytes(files.RequestPath, []);
        var before = files.Snapshot();
        ExplanationFilesAssertions.Parity(files, 2, "Protocol", "Json");
        files.Unchanged(before);
    }

    private static string Target(FileFixture files, string target)
        => target == "binding" ? files.BindingPath : target == "manifest" ? files.ManifestPath : files.QueriesPath;
}
