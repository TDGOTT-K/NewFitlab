using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Data.Import;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class TypeDescriptionTests
{
    [Fact]
    public void EveryTypeAndEveryOfficialLanguageMatchesPinnedSourceExactly()
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "data/source-lock.json")));
        var path = Environment.GetEnvironmentVariable("NENGINE_SDE_ZIP") ?? Path.Join(ScenarioStdioClient.Root,
            ".cache/sde", Path.GetFileName(source.RootElement.GetProperty("sourceUrl").GetString()!));
        using var file = File.OpenRead(path);
        var sha = Convert.ToHexStringLower(SHA256.HashData(file));
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(), sha);
        Assert.Equal(sha, Shared.Data.SourceSha256);
        Assert.Equal(source.RootElement.GetProperty("buildNumber").GetInt32(), Shared.Data.Build);
        using var zip = ZipFile.OpenRead(path);
        using var reader = new StreamReader(zip.Entries.Single(e => e.Name == "types.jsonl").Open());
        var service = new TypeDescriptions(Shared.Data);
        int count = 0, present = 0, translations = 0, empty = 0;
        while (reader.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            var row = document.RootElement;
            var response = service.Describe(new(TypeDescriptions.Version, row.GetProperty("_key").GetInt32()));
            count++;
            if (!row.TryGetProperty("description", out var description))
            { Assert.Null(response.Description); continue; }
            present++;
            Assert.NotNull(response.Description);
            Assert.Equal(description.EnumerateObject().Count(), response.Description.Count);
            foreach (var text in description.EnumerateObject())
            {
                Assert.Equal(text.Value.GetString(), response.Description[text.Name]); translations++;
                if (text.Value.GetString() == "") empty++;
            }
        }
        Assert.Equal(Shared.Data.Types.Length, count); Assert.Equal(52999, count);
        Assert.Equal(34435, present); Assert.Equal(0, empty); Assert.True(translations > 270000);
    }

    [Fact]
    public async Task ActualChildHostAndMcpReturnAllLanguagesAndRealMissingBoundaries()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => t!["name"]!.GetValue<string>() == "catalog.description")!
            ["inputSchema"]!;
        Assert.Equal(TypeDescriptions.Version, schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        // Ship, module, skill, character item, missing description, en-only description.
        foreach (var id in new[] { 587, 2889, 3300, 1373, 0, 91849 })
        {
            var request = new TypeDescriptionRequest(TypeDescriptions.Version, id);
            var expected = JsonSerializer.SerializeToNode(new TypeDescriptions(Shared.Data).Describe(request),
                FitEvalContract.Json)!;
            Assert.True(JsonNode.DeepEquals(expected, (await host.Query("catalog.description", request))["result"]));
            Assert.True(JsonNode.DeepEquals(expected, (await mcp.Tool("catalog.description", request))
                ["structuredContent"]));
            Assert.Equal("official-sde:types.description", expected["source"]!.GetValue<string>());
            Assert.Equal("eve-markup", expected["textFormat"]!.GetValue<string>());
            if (id == 0) Assert.Null(expected["description"]);
            else Assert.Equal(id == 91849 ? 1 : 8, expected["description"]!.AsObject().Count);
        }
    }

    [Fact]
    public async Task MalformedAndUnknownRequestsRejectOnBothActualTransports()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        foreach (var json in JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "tests/fixtures/type-description-v1/invalid.json")))!.AsArray())
        {
            using var document = JsonDocument.Parse(json!.GetValue<string>());
            var rejected = await host.Query("catalog.description", document.RootElement);
            Assert.Null(rejected["result"]); Assert.Equal(-32602, rejected["error"]!["code"]!.GetValue<int>());
            var mcpReply = await mcp.Query("tools/call", new { name = "catalog.description",
                arguments = document.RootElement });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                Assert.Equal(-32602, mcpReply["error"]!["code"]!.GetValue<int>());
            else
            {
                Assert.True(mcpReply["result"]!["isError"]!.GetValue<bool>());
                Assert.Equal(-32602, mcpReply["result"]!["structuredContent"]!["code"]!.GetValue<int>());
            }
            // JsonNode serialization cannot retain duplicate keys: also check the original Host line.
            var raw = server.ProcessLine(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"catalog.description\",\"params\":"
                + document.RootElement.GetRawText() + "}");
            Assert.Equal(-32602, JsonNode.Parse(raw!)!["error"]!["code"]!.GetValue<int>());
        }
    }

    [Fact]
    public async Task ExplicitlySyntheticMissingEmptyAndMarkupControlsUseImporterBinaryReaderAndHostMcp()
    {
        // Not native SDE examples: the pinned source contains no explicit empty description strings.
        using var controls = JsonDocument.Parse("""
            [{"_key":0},{"_key":587,"description":{"en":"","zz":"<b>&amp;</b>\r\n"}},
             {"_key":2889,"description":{}}]
            """);
        var buffer = new SdeImporter.DescriptionBuffer();
        foreach (var row in controls.RootElement.EnumerateArray()) buffer.Add(row);
        var tables = new StaticTables { Types = [.. new[] { 0, 587, 2889 }.Select(id =>
                new TypeRow(id, 0, 0, false, 0, 0, 0, 0, 0, 0, 0, 0))],
            TypeDescriptions = [.. buffer.Types], DescriptionTranslations = [.. buffer.Translations],
            DescriptionBytes = buffer.Bytes() };
        using var output = new MemoryStream(); StaticFormat.Write(tables, output);
        var bytes = output.ToArray(); var extensionAt = bytes.Length - 12 - 12 - 12 - 28 - 20 - buffer.Types.Count * 12
            - buffer.Translations.Count * 16 - buffer.Bytes().Length;
        var data = StaticData.FromTables(StaticFormat.Read(bytes));
        await using var host = new ScenarioStdioClient(new FittingRpcServer(new FittingSession(data)));
        await using var mcp = new McpStdioClient(host: new NEngine.Mcp.McpServer(new FittingSession(data)));
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var id in new[] { 0, 587, 2889 })
        {
            var request = new TypeDescriptionRequest(TypeDescriptions.Version, id);
            var result = (await host.Query("catalog.description", request))["result"]!;
            Assert.True(JsonNode.DeepEquals(result, (await mcp.Tool("catalog.description", request))
                ["structuredContent"]));
            if (id == 0) Assert.Null(result["description"]);
            if (id == 2889) Assert.Empty(result["description"]!.AsObject());
            if (id != 587) continue;
            Assert.Equal("", result["description"]!["en"]!.GetValue<string>());
            Assert.Equal("<b>&amp;</b>\r\n", result["description"]!["zz"]!.GetValue<string>());
            Assert.False(result["description"]!.AsObject().ContainsKey("zh"));
        }
        Assert.Contains("description extension v1", Assert.Throws<InvalidDataException>(
            () => StaticFormat.Read(bytes.AsSpan(0, extensionAt))).Message);
        bytes[extensionAt + 4] = 99;
        Assert.Throws<InvalidDataException>(() => StaticFormat.Read(bytes));
    }
}
