using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Data;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class PilotPlanBoosterEffectsTests
{
    private const string Method = "plan.analyze";
    private const string Booster = """{"kind":"booster","slot":1,"typeId":9950}""";

    [Fact]
    public async Task LiveHostPublishesOfficialChoicesAndCanonicalDraftIdentity()
    {
        await using var host = new ScenarioStdioClient();
        var request = Request($$"""{{Booster}},{"kind":"implant","slot":1,"typeId":2082}""");
        request["selected"] = JsonNode.Parse(Booster);
        var baseline = (await host.Query(Method, request))["result"]!;
        var booster = baseline["boosterEffects"]![0]!;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Booster), booster["item"]));
        Assert.Equal("available", (string?)booster["status"]);
        Assert.Null(booster["unavailableReason"]);
        var effects = booster["effects"]!.AsArray();
        Assert.Equal(new[] { 2737, 2739, 2745, 2749 }, effects.Select(e => (int)e!["effectId"]!));
        Assert.Equal("Shield Capacity Penalty", (string?)effects[0]!["displayName"]);
        Assert.Equal(1089, (int)effects[0]!["chanceAttributeId"]!);
        Assert.All(effects, e => Assert.False((bool)e!["enabled"]!));
        Assert.Equal(1_800_000, (int)baseline["selected"]!["readings"]!["330"]!["value"]!);

        var row = request["items"]![0]!;
        row["enabledSideEffects"] = new JsonArray();
        var empty = (await host.Query(Method, request))["result"]!;
        Assert.True(JsonNode.DeepEquals(baseline, empty));

        row["enabledSideEffects"] = new JsonArray(2749, 2737);
        var chosen = (await host.Query(Method, request))["result"]!;
        var enabled = chosen["boosterEffects"]![0]!["effects"]!.AsArray().Select(e => (bool)e!["enabled"]!);
        Assert.Equal(new[] { true, false, false, true }, enabled);
        const string canonical = """["pilot-plan-v2",[["implant",1,2082,[]],["booster",1,9950,[2737,2749]]]]""";
        var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        Assert.Equal(digest, (string?)chosen["planHash"]);
        Assert.NotEqual((string?)baseline["planHash"], digest);
        Assert.True(JsonNode.DeepEquals(baseline["pilot"], chosen["pilot"]));
        Assert.True(JsonNode.DeepEquals(baseline["selected"], chosen["selected"]));

        row["enabledSideEffects"] = new JsonArray(2737, 2749);
        var items = request["items"]!.AsArray();
        items.RemoveAt(0);
        items.Add(row);
        Assert.True(JsonNode.DeepEquals(chosen, (await host.Query(Method, request))["result"]));
    }

    [Fact]
    public async Task LiveHostDistinguishesEmptyAndUnavailableAndRejectsInvalidChoices()
    {
        await using var host = new ScenarioStdioClient();
        var request = Request("""
            {"kind":"booster","slot":2,"typeId":9950},{"kind":"booster","slot":1,"typeId":28670}
            """);
        var result = (await host.Query(Method, request))["result"]!;
        var effects = result["boosterEffects"]!.AsArray();
        Assert.Equal("available", (string?)effects[0]!["status"]);
        Assert.Empty(effects[0]!["effects"]!.AsArray());
        Assert.Equal("unavailable", (string?)effects[1]!["status"]);
        Assert.Equal("slotNotAdmitted", (string?)effects[1]!["unavailableReason"]);
        Assert.Empty(effects[1]!["effects"]!.AsArray());

        foreach (var row in new[]
        {
            """{"kind":"booster","slot":1,"typeId":9950,"enabledSideEffects":[2735]}""",
            """{"kind":"booster","slot":1,"typeId":9950,"enabledSideEffects":[2737,2737]}""",
            """{"kind":"booster","slot":1,"typeId":9950,"enabledSideEffects":[0]}""",
            """{"kind":"booster","slot":1,"typeId":9950,"enabledSideEffects":null}""",
            """{"kind":"booster","slot":2,"typeId":9950,"enabledSideEffects":[2737]}""",
            """{"kind":"implant","slot":1,"typeId":2082,"enabledSideEffects":[]}""",
        })
            Assert.Equal(-32602, (int)(await host.Query(Method, Request(row)))["error"]!["code"]!);

        request = Request(Booster);
        request["schemaVersion"] = "pilot-plan-v1";
        var basic = (await host.Query(Method, request))["result"]!.AsObject();
        Assert.False(basic.ContainsKey("boosterEffects"));
        request["items"]![0]!["enabledSideEffects"] = new JsonArray();
        Assert.Equal(-32602, (int)(await host.Query(Method, request))["error"]!["code"]!);
    }

    [Fact]
    public void StaticLibraryPreservesDeclarationsAndRequiresTheExtension()
    {
        using var binary = new MemoryStream();
        var tables = new StaticTables { BoosterEffects = [new(2737, 1089, 0, 0)] };
        StaticFormat.Write(tables, binary);
        var bytes = binary.ToArray();
        Assert.Equal(tables.BoosterEffects, StaticFormat.Read(bytes).BoosterEffects);
        Assert.Contains("booster effects extension v1", Assert.Throws<InvalidDataException>(
            () => StaticFormat.Read(bytes.AsSpan(0, bytes.Length - 1))).Message);
    }

    private static JsonNode Request(string rows) => JsonNode.Parse($$$"""
        {"schemaVersion":"pilot-plan-v2","items":[{{{rows}}}],"pilotMode":"untrained",
         "profile":{"defaultLevel":0,"levels":{}}
        }
        """)!;
}
