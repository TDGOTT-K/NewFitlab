using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class McpStationTests
{
    public static IEnumerable<object[]> Cases() => new[] { "mcp-command-contract-682.json", "docking-cycle-681.json" }
        .SelectMany(file => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root, "cases", file)))!
            .AsArray())
        .Select(c => new object[] { c!["id"]!.GetValue<string>(), c.ToJsonString() });

    [Theory, MemberData(nameof(Cases))]
    public async Task Discovery_commands_and_replay_round_trip_over_stdio(string id, string json)
    {
        var test = JsonNode.Parse(json)!;
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var listed = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        foreach (var check in test["discovery"]!.AsArray())
        {
            var schema = listed.Single(t => t!["name"]!.GetValue<string>() == check!["tool"]!.GetValue<string>())!
                ["inputSchema"]!;
            Checks(id, schema, check!["checks"]!);
        }
        static JsonNode Content(JsonNode tool)
        {
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false, tool.ToJsonString());
            return tool["structuredContent"]!;
        }
        var input = test["input"]!;
        foreach (var invalid in test["invalidOpen"]!.AsArray())
        {
            var spec = invalid as JsonObject;
            var bad = spec?["arguments"] ?? spec ?? input.DeepClone();
            if (invalid is JsonArray) bad["commands"] = invalid.DeepClone();
            var error = await client.Tool("scenario.open", bad);
            Assert.True(error["isError"]!.GetValue<bool>());
            Assert.Equal(spec?["checks"]?["code"]?.GetValue<int>() ?? -32602,
                error["structuredContent"]!["code"]!.GetValue<int>());
            if (spec?["checks"] is { } checks) Checks(id, error["structuredContent"]!, checks);
        }
        var opened = Content(await client.Tool("scenario.open", input));
        var sessionId = opened["sessionId"]!.GetValue<string>();
        if (test["ruleSetIdRoundTrip"]?.GetValue<bool>() == true)
        {
            var args = input.DeepClone();
            foreach (var ruleSetId in new[] { null, opened["manifest"]!["ruleSetId"]!.GetValue<string>() })
            {
                args["ruleSetId"] = ruleSetId;
                var next = Content(await client.Tool("scenario.open", args));
                Content(await client.Tool("scenario.close", new { sessionId = next["sessionId"]!.GetValue<string>() }));
            }
        }
        foreach (var step in test["steps"]!.AsArray())
        {
            var args = step!["arguments"]!.DeepClone(); args["sessionId"] = sessionId;
            if (args["expectedRevision"] is not null) args["opId"] = Guid.NewGuid().ToString();
            var response = await client.Tool(step["tool"]!.GetValue<string>(), args);
            Assert.Equal(step["error"]?.GetValue<bool>() ?? false, response["isError"]?.GetValue<bool>() ?? false);
            var result = response["structuredContent"]!;
            if (result["frames"] is JsonArray frames)
            {
                result["events"] = new JsonArray(frames.SelectMany(f => f!["events"]!.AsArray())
                    .Select(e => e!.DeepClone()).ToArray());
                result["rejections"] = new JsonArray(result["events"]!.AsArray()
                    .Where(e => e!["kind"]!.GetValue<string>() == "commandRejected")
                    .Select(e => e!.DeepClone()).ToArray());
            }
            Checks(id, result, step["checks"]!);
        }
        using var file = new ReplayTestFile();
        Content(await client.Tool("scenario.export", new { sessionId, path = file.Path })); file.Verify();
        Content(await client.Tool("scenario.close", new { sessionId }));
    }

    private static void Checks(string id, JsonNode result, JsonNode checks)
    {
        foreach (var (path, expected) in checks.AsObject())
        {
            JsonNode? actual = result;
            foreach (var part in path.Split('/'))
                actual = part.Contains('=') ? actual!.AsArray().Single(n =>
                    n![part.Split('=')[0]]!.GetValue<string>() == part.Split('=')[1])
                    : actual is JsonArray a ? a[int.Parse(part, System.Globalization.CultureInfo.InvariantCulture)]
                    : actual![part];
            Assert.True(JsonNode.DeepEquals(expected, actual), id + "/" + path + ": " + actual);
        }
    }
}
