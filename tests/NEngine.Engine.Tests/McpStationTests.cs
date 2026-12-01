using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class McpStationTests
{
    public static IEnumerable<object[]> Cases() => JsonNode.Parse(File.ReadAllText(
            Path.Join(ScenarioStdioClient.Root, "cases", "mcp-station-catalogs.json")))!.AsArray()
        .Select(file => file!.GetValue<string>())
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
        if (test["delayPayload"]?.GetValue<string>() is { } payload)
            await CheckDelayBoundaries(input, payload);
        foreach (var invalid in test["invalidOpen"]!.AsArray())
        {
            var spec = invalid as JsonObject;
            var bad = spec?["arguments"] ?? spec ?? input.DeepClone();
            if (invalid is JsonArray) bad["commands"] = invalid.DeepClone();
            var error = await client.Tool("scenario.open", bad);
            Assert.True(error["isError"]!.GetValue<bool>());
            Assert.Equal(-32602, error["structuredContent"]!["code"]!.GetValue<int>());
            if (spec?["checks"] is { } checks) Checks(id, error["structuredContent"]!, checks);
        }
        var opened = Content(await client.Tool("scenario.open", input));
        var seed = input["seed"]!.GetValue<ulong>();
        Assert.Equal(seed, opened["manifest"]!["seed"]!.GetValue<ulong>());
        var sessionId = opened["sessionId"]!.GetValue<string>();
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
        using var file = new ReplayTestFile("station replay ");
        Content(await client.Tool("scenario.export", new { sessionId, path = file.Path })); file.Verify();
        var header = file.Read()[0];
        Assert.Equal(seed, header["manifest"]!["seed"]!.GetValue<ulong>());
        Assert.Equal(seed, header["input"]!["seed"]!.GetValue<ulong>());
        Content(await client.Tool("scenario.close", new { sessionId }));

        async Task CheckDelayBoundaries(JsonNode input, string payload)
        {
            var amended = input.DeepClone();
            var delay = amended["commands"]![0]!["command"]![payload]!;
            delay["delayUs"] = 9223372036854775808UL;
            var invalid = await client.Tool("scenario.open", amended);
            Assert.True(invalid["isError"]!.GetValue<bool>());
            Assert.Equal(-32602, invalid["structuredContent"]!["code"]!.GetValue<int>());
            foreach (var value in new[] { 72057594037927936L, 72057594037927940L, 4611686018427387904L })
            {
                delay["delayUs"] = value;
                var session = Content(await client.Tool("scenario.open", amended))["sessionId"]!.GetValue<string>();
                Content(await client.Tool("scenario.step", new { sessionId = session, ticks = 1, expectedRevision = 0,
                    opId = Guid.NewGuid().ToString(), budgetMs = 30000 }));
                using var replay = new ReplayTestFile("authored delay ");
                Content(await client.Tool("scenario.export", new { sessionId = session, path = replay.Path }));
                var lines = replay.Read();
                foreach (var commands in new[] { lines[0]["input"]!["commands"], lines[2]["record"]!["commands"] })
                    Assert.Equal(value, commands![0]!["command"]![payload]!["delayUs"]!.GetValue<long>());
                replay.Verify();
                Content(await client.Tool("scenario.close", new { sessionId = session }));
            }
        }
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
