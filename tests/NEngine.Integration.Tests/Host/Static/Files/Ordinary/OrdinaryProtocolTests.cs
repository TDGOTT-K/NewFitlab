using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary;

[Collection("T119Files")]
public sealed class OrdinaryProtocolTests(FileControlFixture fixture)
{
    [Theory]
    [InlineData("null", "Schema", "$")]
    [InlineData("[]", "Schema", "$")]
    [InlineData("{}", "Schema", "$.queries")]
    [InlineData("{\"queries\":null}", "Schema", "$.queries")]
    [InlineData("{\"queries\":{}}", "Schema", "$.queries")]
    [InlineData("{\"queries\":[] ,\"queries\":[]}", "DuplicateField", "$.queries")]
    [InlineData("{\"selections\":[],\"queries\":[]}", "Schema", "$.selections")]
    [InlineData("{\"queries\":[],\"extra\":null}", "Schema", "$.extra")]
    [InlineData("{\"queries\":[null]}", "Schema", "$.queries[0]")]
    [InlineData("{\"queries\":[[]]}", "Schema", "$.queries[0]")]
    [InlineData("{\"queries\":[true]}", "Schema", "$.queries[0]")]
    [InlineData("{\"queries\":[1]}", "Schema", "$.queries[0]")]
    [InlineData("{\"queries\":[{\"extra\":null}]}", "Schema", "$.queries[0].extra")]
    [InlineData("{\"queries\":[{},{}]}", "Schema", "$.queries[0].itemId")]
    public void Strict_top_level_and_element_shapes_keep_original_error_fields(string text,
        string category, string field)
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, [], []);
        FileFixture.Text(files.QueriesPath, text);
        var before = files.Snapshot();
        var result = OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", category, legacy: false);
        using var doc = JsonDocument.Parse(result.Output); var error = doc.RootElement.GetProperty("error");
        Assert.Equal(field, error.GetProperty("field").GetString());
        Assert.Equal(files.QueriesPath, error.GetProperty("path").GetString());
        foreach (var name in new[] { "line", "bytePosition", "id", "otherSource" })
            Assert.Equal(JsonValueKind.Null, error.GetProperty(name).ValueKind);
        files.Unchanged(before);
    }

    [Theory]
    [InlineData("itemId", "null")] [InlineData("itemId", "0")] [InlineData("itemId", "true")]
    [InlineData("itemId", "[]")] [InlineData("itemId", "{}")]
    [InlineData("attributeId", "null")] [InlineData("attributeId", "\"1\"")]
    [InlineData("attributeId", "true")] [InlineData("attributeId", "[]")] [InlineData("attributeId", "{}")]
    [InlineData("attributeId", "1.5")] [InlineData("attributeId", "2147483648")]
    [InlineData("attributeId", "-2147483649")]
    [InlineData("allowDeclaredDefault", "null")] [InlineData("allowDeclaredDefault", "0")]
    [InlineData("allowDeclaredDefault", "\"false\"")] [InlineData("allowDeclaredDefault", "[]")]
    [InlineData("allowDeclaredDefault", "{}")]
    public void Every_member_is_required_unique_and_strictly_typed_at_actual_array_index(string field, string literal)
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, [], []);
        var valid = JsonNode.Parse("{\"itemId\":\"ship\",\"attributeId\":49,\"allowDeclaredDefault\":false}")!;
        var row = valid.DeepClone().AsObject(); row[field] = JsonNode.Parse(literal);
        Reject(row.ToJsonString(), "Schema");
        Assert.True(row.Remove(field)); Reject(row.ToJsonString(), "Schema");
        Reject(valid.ToJsonString()[..^1] + ",\"" + field + "\":" + valid[field]!.ToJsonString() + "}",
            "DuplicateField");

        void Reject(string broken, string category)
        {
            FileFixture.Text(files.QueriesPath, "{\"queries\":[" + valid.ToJsonString() + "," + broken + "]}");
            var actual = OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", category, legacy: false);
            using var json = JsonDocument.Parse(actual.Output);
            Assert.Equal("$.queries[1]." + field,
                json.RootElement.GetProperty("error").GetProperty("field").GetString());
        }
    }

    [Fact]
    public void Query_array_uses_same_element_parser_but_explicit_selection_priority_is_unchanged()
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, [], []);
        const string broken = "[{\"itemId\":\"ship\",\"attributeId\":49,\"allowDeclaredDefault\":null}]";
        FileFixture.Text(files.QueriesPath, "{\"queries\":" + broken + "}");
        var ordinary = OrdinaryFileChecks.Run(files, false);
        FileFixture.Text(files.QueriesPath, "{\"selections\":[],\"queries\":" + broken + "}");
        Assert.Equal(ordinary.Output, files.Run().Output);
        FileFixture.Text(files.QueriesPath, "{\"selections\":[null],\"queries\":" + broken + "}");
        using var explicitError = FileFixture.Error(files.Run(), 2, "Protocol", "Schema");
        Assert.Equal("$.selections[0]",
            explicitError.RootElement.GetProperty("error").GetProperty("field").GetString());
    }

    [Theory]
    [InlineData("binding")] [InlineData("manifest")] [InlineData("queries")]
    public void Json_coordinates_and_queries_before_request_structure_remain_original(string target)
    {
        using var files = OrdinaryFileChecks.Create(fixture.Data, Encoding.UTF8.GetBytes("{bad-request"), []);
        var path = target == "binding" ? files.BindingPath
            : target == "manifest" ? files.ManifestPath : files.QueriesPath;
        var raw = Encoding.UTF8.GetBytes("{\n \"broken\": ]}"); File.WriteAllBytes(path, raw);
        var expected = Assert.ThrowsAny<JsonException>(() => JsonDocument.Parse(raw));
        var actual = OrdinaryFileChecks.ErrorParity(files, 2, "Protocol", "Json");
        using var json = JsonDocument.Parse(actual.Output); var error = json.RootElement.GetProperty("error");
        Assert.Equal(expected.Path, error.GetProperty("field").GetString());
        Assert.Equal(expected.Message, error.GetProperty("detail").GetString());
        Assert.Equal(expected.LineNumber, error.GetProperty("line").GetInt64());
        Assert.Equal(expected.BytePositionInLine, error.GetProperty("bytePosition").GetInt64());
        Assert.Equal(path, error.GetProperty("path").GetString());
    }
}
