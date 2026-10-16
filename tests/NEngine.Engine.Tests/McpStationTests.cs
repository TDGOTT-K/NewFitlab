using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class McpStationTests
{
    [Fact]
    public async Task Discovery_advertises_station_contract_and_manual_resupply_round_trips_over_stdio()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var listed = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        JsonNode Properties(string tool) => listed.Single(t => t!["name"]!.GetValue<string>() == tool)!
            ["inputSchema"]!["properties"]!;
        var open = Properties("scenario.open");
        var stationArray = open["stations"]!["oneOf"]![0]!;
        Assert.Equal("null", open["stations"]!["oneOf"]![1]!["type"]!.GetValue<string>());
        Assert.Equal("array", stationArray["type"]!.GetValue<string>());
        Assert.Equal(1, stationArray["maxItems"]!.GetValue<int>());
        var station = stationArray["items"]!;
        Assert.False(station["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(new[] { "id", "serviceDurationUs" }, station["required"]!.AsArray()
            .Select(n => n!.GetValue<string>()));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""
            {"id":{"type":"string"},
             "serviceDurationUs":{"type":"integer","minimum":1,"maximum":3600000000},
             "chargeTypeId":{"type":"integer","minimum":0},
             "initialQuantity":{"type":"integer","minimum":0}}
            """), station["properties"]));
        var quantity = Properties("scenario.apply")["commands"]!["items"]!["properties"]!["quantity"];
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""
            {"oneOf":[{"type":"integer","minimum":1,"maximum":100000000},{"type":"null"}]}
            """), quantity));
        Assert.True(JsonNode.DeepEquals(quantity,
            open["commands"]!["oneOf"]![0]!["items"]!["properties"]!["command"]!["properties"]!["quantity"]));

        var input = new ScenarioInput(17, 14, [new("red", "Red", "#c44")],
            [new("rifter", "red", "Rifter", CombatReplaySessionTests.Fit(
                "[Rifter, station]\nExpanded Cargohold II\n\n\n200mm AutoCannon II, EMP S\n"))],
            [new(1, "red", new("rifter", "dock", Target: "jita")),
             new(2, "red", new("rifter", "resupply", Quantity: 7)),
             new(14, "red", new("rifter", "undock"))],
            Stations: [new("jita", 5_000_000, 185, 10)]);
        static JsonNode Content(JsonNode tool)
        {
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false, tool.ToJsonString());
            return tool["structuredContent"]!;
        }
        var sessionId = Content(await client.Tool("scenario.open", input))["sessionId"]!.GetValue<string>();
        var first = Content(await client.Tool("scenario.step", new
            { sessionId, opId = Guid.NewGuid(), expectedRevision = 0, ticks = 7, budgetMs = 30000 }));
        static IEnumerable<JsonNode> Events(JsonNode step) => step["frames"]!.AsArray()
            .SelectMany(f => f!["events"]!.AsArray()).Select(e => e!);
        Assert.Contains(Events(first), e => e["kind"]!.GetValue<string>() == "resupplied"
            && e["quantity"]!.GetValue<double>() == 7);
        var apply = Content(await client.Tool("scenario.apply", new
        {
            sessionId, opId = Guid.NewGuid(), expectedRevision = 1, owner = "red",
            commands = new[] { new ReplayCommand("rifter", "resupply", Quantity: 100) },
        }));
        Assert.True(apply["accepted"]!.GetValue<bool>());
        var second = Content(await client.Tool("scenario.step", new
            { sessionId, opId = Guid.NewGuid(), expectedRevision = 2, ticks = 7, budgetMs = 30000 }));
        var transfer = Assert.Single(Events(second), e => e["kind"]!.GetValue<string>() == "resupplied");
        Assert.Equal("jita", transfer["targetId"]!.GetValue<string>());
        Assert.Equal(100, transfer["quantity"]!.GetValue<double>());
        Assert.Equal(185, transfer["chargeTypeId"]!.GetValue<int>());
        Assert.DoesNotContain(Events(first).Concat(Events(second)),
            e => e["kind"]!.GetValue<string>() == "commandRejected");
        Assert.Equal("undocked", second["frames"]!.AsArray()[^1]!["stations"]![0]!["ships"]!["rifter"]!
            .GetValue<string>());
        Content(await client.Tool("scenario.close", new { sessionId }));
    }
}
