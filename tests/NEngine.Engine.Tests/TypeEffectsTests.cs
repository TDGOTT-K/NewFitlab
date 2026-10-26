using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class TypeEffectsTests
{
    private static readonly int[] Samples = [0, 587, 438, 2048, 3300, 9942, 447, 484];
    private static string FileAt(string path) => File.ReadAllText(Path.Join(ScenarioStdioClient.Root, path));

    [Fact]
    public void RealSamplesMatchPinnedSourceDeclarationsAndAttributeMetadata()
    {
        using var source = JsonDocument.Parse(FileAt("data/source-lock.json"));
        var path = Environment.GetEnvironmentVariable("NENGINE_SDE_ZIP") ?? Path.Join(ScenarioStdioClient.Root,
            ".cache/sde", Path.GetFileName(source.RootElement.GetProperty("sourceUrl").GetString()!));
        using var file = File.OpenRead(path);
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(),
            Convert.ToHexStringLower(SHA256.HashData(file)));
        using var zip = ZipFile.OpenRead(path);
        var effects = Rows(zip, "dogmaEffects"); var dogma = Rows(zip, "typeDogma");
        var attributes = Rows(zip, "dogmaAttributes"); var units = Rows(zip, "dogmaUnits");
        var service = new TypeEffects(Shared.Data);
        foreach (var id in Samples)
        {
            var result = service.Describe(new(TypeEffects.Version, id));
            Assert.Equal(source.RootElement.GetProperty("sha256").GetString(), result.DataSourceSha256);
            Assert.Equal(source.RootElement.GetProperty("buildNumber").GetInt32(), result.DataBuild);
            var declarations = dogma.TryGetValue(id, out var type) && type.TryGetProperty("dogmaEffects", out var list)
                ? list.EnumerateArray().OrderBy(e => e.GetProperty("effectID").GetInt32()).ToArray() : [];
            Assert.Equal(declarations.Length, result.Effects.Count);
            for (var i = 0; i < declarations.Length; i++)
            {
                var actual = result.Effects[i]; var declaration = declarations[i]; var raw = effects[actual.EffectId];
                Assert.Equal(declaration.GetProperty("effectID").GetInt32(), actual.EffectId);
                Assert.Equal(declaration.GetProperty("isDefault").GetBoolean(), actual.IsDefault);
                Assert.Equal(raw.GetProperty("name").GetString(), actual.Name);
                Assert.Equal(raw.GetProperty("effectCategoryID").GetInt32(), actual.Category);
                Assert.Equal(raw.TryGetProperty("isOffensive", out var offensive) && offensive.GetBoolean(),
                    actual.IsOffensive);
                Assert.Equal(raw.TryGetProperty("isAssistance", out var assistance) && assistance.GetBoolean(),
                    actual.IsAssistance);
                CheckAttribute(raw, "durationAttributeID", actual.DurationAttribute, attributes, units);
                CheckAttribute(raw, "dischargeAttributeID", actual.DischargeAttribute, attributes, units);
                CheckAttribute(raw, "rangeAttributeID", actual.RangeAttribute, attributes, units);
                CheckAttribute(raw, "falloffAttributeID", actual.FalloffAttribute, attributes, units);
                CheckAttribute(raw, "trackingSpeedAttributeID", actual.TrackingSpeedAttribute, attributes, units);
                CheckAttribute(raw, "resistanceAttributeID", actual.ResistanceAttribute, attributes, units);
                var modifiers = raw.TryGetProperty("modifierInfo", out var info) ? info.EnumerateArray().ToArray() : [];
                Assert.Equal(modifiers.Length, actual.Modifiers.Count);
                for (var j = 0; j < modifiers.Length; j++)
                {
                    var m = modifiers[j]; var a = actual.Modifiers[j];
                    Assert.Equal(j, a.DeclarationIndex); Assert.Equal(m.GetProperty("func").GetString(), a.Func);
                    var domain = m.GetProperty("domain").GetString();
                    Assert.Equal(domain == "target" ? "targetID" : domain, a.Domain);
                    Assert.Equal(m.TryGetProperty("operation", out var op) ? (int?)op.GetInt32() : null, a.Operation);
                    CheckAttribute(m, "modifiedAttributeID", a.ModifiedAttribute, attributes, units);
                    CheckAttribute(m, "modifyingAttributeID", a.ModifyingAttribute, attributes, units);
                    var filter = new[] { ("groupID", "groupId"), ("skillTypeID", "skillTypeId"),
                        ("effectID", "effectId") }.FirstOrDefault(p => m.TryGetProperty(p.Item1, out _));
                    Assert.Equal(filter == default ? null : new CatalogModifierFilter(filter.Item2,
                        m.GetProperty(filter.Item1).GetInt32()), a.Filter);
                }
            }
        }
        Assert.False(Shared.Data.Type(0).Published);
        Assert.Empty(service.Describe(new(TypeEffects.Version, 0)).Effects);
        Assert.Equal(-1, service.Describe(new(TypeEffects.Version, 484)).Effects.Single(e => e.EffectId == 253)
            .Modifiers[0].Operation);
    }

    [Fact]
    public async Task ActualChildHostAndMcpAgreeAndDiscoverTheStrictRequest()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => t!["name"]!.GetValue<string>() == "catalog.effects")!["inputSchema"]!;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(TypeEffects.Version, schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        Assert.Equal(new[] { "schemaVersion", "typeId" },
            schema["required"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal(int.MaxValue, schema["properties"]!["typeId"]!["maximum"]!.GetValue<int>());
        foreach (var id in Samples)
        {
            var request = new TypeEffectsRequest(TypeEffects.Version, id);
            var expected = JsonSerializer.SerializeToNode(new TypeEffects(Shared.Data).Describe(request),
                FitEvalContract.Json);
            Assert.True(JsonNode.DeepEquals(expected, (await host.Query("catalog.effects", request))["result"]));
            var response = await mcp.Tool("catalog.effects", request);
            Assert.True(JsonNode.DeepEquals(expected, response["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(expected,
                JsonNode.Parse(response["content"]![0]!["text"]!.GetValue<string>())));
        }
    }

    [Fact]
    public async Task MalformedAndUnknownRequestsDeterministicallyRejectOnBothTransports()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        foreach (var sample in JsonNode.Parse(FileAt("tests/fixtures/type-effects-v1/invalid.json"))!.AsArray())
        {
            using var document = JsonDocument.Parse(sample!.GetValue<string>());
            var rejected = await host.Query("catalog.effects", document.RootElement);
            Assert.Null(rejected["result"]); Assert.Equal(-32602, rejected["error"]!["code"]!.GetValue<int>());
            var reply = await mcp.Query("tools/call",
                new { name = "catalog.effects", arguments = document.RootElement });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
            else
            {
                Assert.True(reply["result"]!["isError"]!.GetValue<bool>());
                Assert.Equal(-32602, reply["result"]!["structuredContent"]!["code"]!.GetValue<int>());
            }
            var raw = server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"catalog.effects\",\"params\":"
                + document.RootElement.GetRawText() + "}");
            Assert.Equal(-32602, JsonNode.Parse(raw!)!["error"]!["code"]!.GetValue<int>());
        }
    }

    [Fact]
    public async Task ExplicitlySyntheticUnresolvedAndMissingMetadataStayDistinctFromEmptyDeclarations()
    {
        // No dangling positive reference exists in the pinned source. This is a synthetic boundary control,
        // not a native source sample, fit result or evidence of an executable effect.
        var tables = new StaticTables {
            Types = [new(1, 0, 0, false, 0, 0, 0, 1, 0, 0, 0, 0),
                new(2, 0, 0, false, 0, 0, 1, 1, 0, 0, 0, 0)],
            TypeEffects = [new(1, false), new(2, false)],
            Effects = [new(1, EffectCategory.Passive, false, false, -1, 999, 0, -1, -1, -1, 0, 1, 0, 0),
                new(2, EffectCategory.Passive, false, false, -1, -1, -1, -1, -1, -1, 1, 0, 0, 0)],
            Attributes = [new(0, 0, false, false, -1, -1, -1, 0, 0)],
            Modifiers = [new(ModifierFunc.ItemModifier, ModifierDomain.Item, -1, 999, -1, -1)] };
        using var binary = new MemoryStream(); StaticFormat.Write(tables, binary);
        var data = StaticData.FromTables(StaticFormat.Read(binary.ToArray()));
        await using var host = new ScenarioStdioClient(new FittingRpcServer(new FittingSession(data)));
        await using var mcp = new McpStdioClient(host: new NEngine.Mcp.McpServer(new FittingSession(data)));
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var id in new[] { 1, 2 })
        {
            var request = new TypeEffectsRequest(TypeEffects.Version, id);
            var actual = (await host.Query("catalog.effects", request))["result"]!;
            Assert.True(JsonNode.DeepEquals(actual, (await mcp.Tool("catalog.effects", request))["structuredContent"]));
        }
        var effect = Assert.Single(new TypeEffects(data).Describe(new(TypeEffects.Version, 1)).Effects);
        Assert.Null(effect.DurationAttribute); Assert.Equal(new(999, null), effect.DischargeAttribute);
        Assert.Equal(0, effect.RangeAttribute!.AttributeId); Assert.NotNull(effect.RangeAttribute.Info);
        Assert.Empty(effect.RangeAttribute.Info.DisplayName); Assert.Null(effect.RangeAttribute.Info.UnitId);
        Assert.Null(effect.RangeAttribute.Info.Unit);
        var modifier = Assert.Single(effect.Modifiers);
        Assert.Null(modifier.ModifyingAttribute); Assert.Equal(-1, modifier.Operation); Assert.Null(modifier.Filter);
        Assert.Equal(new(999, null), modifier.ModifiedAttribute);
        Assert.Empty(Assert.Single(new TypeEffects(data).Describe(new(TypeEffects.Version, 2)).Effects).Modifiers);
    }

    private static Dictionary<int, JsonElement> Rows(ZipArchive zip, string table)
    {
        using var reader = new StreamReader(zip.Entries.Single(e => e.Name == table + ".jsonl").Open());
        var rows = new Dictionary<int, JsonElement>();
        while (reader.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line); var row = document.RootElement;
            rows.Add(row.GetProperty("_key").GetInt32(), row.Clone());
        }
        return rows;
    }

    private static void CheckAttribute(JsonElement row, string key, CatalogAttributeReference? actual,
        Dictionary<int, JsonElement> definitions, Dictionary<int, JsonElement> units)
    {
        if (!row.TryGetProperty(key, out var value)) { Assert.Null(actual); return; }
        Assert.NotNull(actual); Assert.Equal(value.GetInt32(), actual.AttributeId);
        var definition = definitions[actual.AttributeId]; Assert.NotNull(actual.Info);
        Assert.Equal(definition.GetProperty("name").GetString(), actual.Info.Name);
        CheckNames(definition, actual.Info.DisplayName);
        if (!definition.TryGetProperty("unitID", out var unit))
        { Assert.Null(actual.Info.UnitId); Assert.Null(actual.Info.Unit); return; }
        Assert.Equal(unit.GetInt32(), actual.Info.UnitId); Assert.NotNull(actual.Info.Unit);
        CheckNames(units[unit.GetInt32()], actual.Info.Unit.DisplayName);
    }

    private static void CheckNames(JsonElement raw, IReadOnlyDictionary<string, string> actual)
    {
        var names = raw.TryGetProperty("displayName", out var value) ? value.EnumerateObject()
            .Where(p => p.Name is "en" or "zh" or "ja" or "de" or "ru" or "fr")
            .ToDictionary(p => p.Name, p => p.Value.GetString()!) : [];
        Assert.Equal(names.OrderBy(p => p.Key), actual.OrderBy(p => p.Key));
    }
}
