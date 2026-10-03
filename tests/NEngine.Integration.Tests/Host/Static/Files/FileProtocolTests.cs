using System.Text;
using System.Text.Json;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files;

[Collection("T119Files")]
public sealed class FileProtocolTests(FileControlFixture fixture)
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
    public void Strict_control_schema_is_reported_at_actual_field(string target, string text,
        string category, string field)
    {
        var data = fixture.Data;
        using var files = new FileFixture(data, InstanceFixture.Bytes(InstanceFixture.BasicRequest()), [], []);
        var path = target == "binding" ? files.BindingPath : target == "manifest" ? files.ManifestPath
            : files.QueriesPath;
        FileFixture.Text(path, text);
        var before = files.Snapshot();
        using var doc = FileFixture.Error(files.Run(), 2, "Protocol", category);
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
    public void Every_binding_member_is_strictly_typed(string field, string literal)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(files.BindingPath))!;
        node[field] = System.Text.Json.Nodes.JsonNode.Parse(literal);
        File.WriteAllBytes(files.BindingPath, InstanceFixture.Bytes(node));
        using var doc = FileFixture.Error(files.Run(), 2, "Protocol", "Schema");
        Assert.Equal("$." + field, doc.RootElement.GetProperty("error").GetProperty("field").GetString());
    }

    [Theory]
    [InlineData("format")]
    [InlineData("sourceCommit")]
    [InlineData("buildNumber")]
    [InlineData("officialArchiveSha256")]
    [InlineData("manifestSha256")]
    public void Independent_binding_cannot_omit_any_identity_member(string field)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(files.BindingPath))!.AsObject();
        Assert.True(node.Remove(field));
        File.WriteAllBytes(files.BindingPath, InstanceFixture.Bytes(node));
        using var doc = FileFixture.Error(files.Run(), 2, "Protocol", "Schema");
        Assert.Equal("$." + field, doc.RootElement.GetProperty("error").GetProperty("field").GetString());
    }

    [Theory]
    [InlineData("binding")]
    [InlineData("manifest")]
    [InlineData("queries")]
    public async Task Json_error_uses_original_zero_based_coordinates_and_document_path(string target)
    {
        using var files = new FileFixture(fixture.Data, [], [], []);
        var path = target == "binding" ? files.BindingPath : target == "manifest" ? files.ManifestPath
            : files.QueriesPath;
        var raw = Encoding.UTF8.GetBytes("{\n \"broken\": ]}");
        File.WriteAllBytes(path, raw);
        var expected = Assert.ThrowsAny<JsonException>(() => JsonDocument.Parse(raw));
        var before = files.Snapshot();
        var actual = files.Run();
        using var doc = FileFixture.Error(actual, 2, "Protocol", "Json");
        var error = doc.RootElement.GetProperty("error");
        Assert.Equal(path, error.GetProperty("path").GetString());
        Assert.Equal(expected.Path, error.GetProperty("field").GetString());
        Assert.Equal(expected.LineNumber, error.GetProperty("line").GetInt64());
        Assert.Equal(expected.BytePositionInLine, error.GetProperty("bytePosition").GetInt64());
        Assert.Equal(expected.Message, error.GetProperty("detail").GetString());
        Assert.Equal(1L, expected.LineNumber);
        if (target == "queries")
        {
            var process = await FileFixture.Process(files.Arguments);
            Assert.Equal(2, process.ExitCode); Assert.Equal(actual.Output, process.Output);
        }
        files.Unchanged(before);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("queries")]
    [InlineData("selections")]
    public void Empty_and_duplicate_lists_reach_graph_admission_without_automatic_selection(string kind)
    {
        var data = NEngine.Integration.Tests.NativeFitting.Graph.NativeGraphFixture.Files(); data.Seal();
        var request = InstanceFixture.Bytes(NEngine.Integration.Tests.NativeFitting.Effects.Declarative
            .EffectFixture.Request());
        NEngine.Admission.NativeFitting.EveNativeEffectSelection[] selections = kind == "selections"
            ? [new("module.gun2", 9000), new("module.gun2", 9000)] : [];
        NEngine.Admission.Static.StaticAttributeQuery[] roots = kind == "empty" ? [] : kind == "queries"
            ? [new("ship", 37), new("ship", 37, true)] : [new("ship", 37)];
        using var files = new FileFixture(data, request, selections, roots);
        var expected = ServiceAssertions.Check(new(data.Admit()), request, selections, roots);
        Assert.Equal(EveNativeStaticState.GraphRejected, expected.State);
        Assert.Equal(kind == "selections" ? "Selections" : kind == "empty" ? "Budget" : "Queries",
            expected.GraphAdmission!.Error!.Category.ToString());
        var actual = files.Run();
        FileFixture.Output(expected, actual.ExitCode, actual.Output);
    }

    [Fact]
    public void Loading_order_prioritizes_binding_then_data_then_request_then_queries()
    {
        var data = fixture.Data;
        using var files = new FileFixture(data, [], [], []);
        File.Delete(files.ManifestPath); FileFixture.Text(files.BindingPath, "{}");
        using var binding = FileFixture.Error(files.Run(), 2, "Protocol", "Schema");
        files.Binding(data.Binding); File.WriteAllBytes(files.ManifestPath, data.ManifestBytes);
        files.Binding(data.Binding with { BuildNumber = 0 });
        File.Delete(files.RequestPath); File.Delete(files.QueriesPath);
        using var admission = FileFixture.Error(files.Run(), 4, "Data", "Identity");
        files.Binding(data.Binding); FileFixture.Text(files.QueriesPath, "{}");
        using var request = FileFixture.Error(files.Run(), 3, "File", "Io");
        Assert.Equal(files.RequestPath, request.RootElement.GetProperty("error").GetProperty("path").GetString());
    }
}
