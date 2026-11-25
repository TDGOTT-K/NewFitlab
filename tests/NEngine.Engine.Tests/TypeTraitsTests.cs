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

public sealed class TypeTraitsTests
{
    [Fact]
    public void EveryPinnedSourceRowAndEveryMissingTypeMatchesImportedPresenceAndRawDeclarations()
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "data/source-lock.json")));
        var path = Environment.GetEnvironmentVariable("NENGINE_SDE_ZIP") ?? Path.Join(ScenarioStdioClient.Root,
            ".cache/sde", Path.GetFileName(source.RootElement.GetProperty("sourceUrl").GetString()!));
        using var file = File.OpenRead(path);
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(),
            Convert.ToHexStringLower(SHA256.HashData(file)));
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(), Shared.Data.SourceSha256);
        Assert.Equal(source.RootElement.GetProperty("buildNumber").GetInt32(), Shared.Data.Build);
        using var zip = ZipFile.OpenRead(path);
        using var reader = new StreamReader(zip.Entries.Single(e => e.Name == "typeBonus.jsonl").Open());
        var seen = new HashSet<int>(); var service = new TypeTraits(Shared.Data);
        while (reader.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line); var raw = document.RootElement;
            var id = raw.GetProperty("_key").GetInt32(); Assert.True(seen.Add(id));
            var actual = service.Describe(new(TypeTraits.Version, id)).Traits!;
            Assert.Equal(raw.TryGetProperty("iconID", out var icon) ? (int?)icon.GetInt32() : null, actual.IconId);
            CheckBonuses(raw, "roleBonuses", actual.RoleBonuses); CheckBonuses(raw, "miscBonuses", actual.MiscBonuses);
            if (!raw.TryGetProperty("types", out var groups)) { Assert.Null(actual.Types); continue; }
            Assert.NotNull(actual.Types); Assert.Equal(groups.GetArrayLength(), actual.Types.Count);
            var i = 0;
            foreach (var group in groups.EnumerateArray())
            {
                var skill = actual.Types[i]; Assert.Equal(i++, skill.DeclarationIndex);
                Assert.Equal(group.GetProperty("_key").GetInt32(), skill.SkillTypeId);
                CheckBonuses(group, "_value", skill.Bonuses);
            }
        }
        Assert.Equal(652, seen.Count);
        foreach (var type in Shared.Data.Types)
            Assert.Equal(seen.Contains(type.TypeId), Shared.Data.TryGetTypeTraits(type.TypeId, out _));
    }

    private static void CheckBonuses(JsonElement raw, string field, IReadOnlyList<CatalogTraitBonus>? actual)
    {
        if (!raw.TryGetProperty(field, out var list)) { Assert.Null(actual); return; }
        Assert.NotNull(actual); Assert.Equal(list.GetArrayLength(), actual.Count);
        var i = 0;
        foreach (var row in list.EnumerateArray())
        {
            var a = actual[i]; Assert.Equal(i++, a.DeclarationIndex);
            Assert.Equal(row.TryGetProperty("bonus", out var b) ? (double?)b.GetDouble() : null, a.Bonus);
            Assert.Equal(row.TryGetProperty("importance", out var p) ? (int?)p.GetInt32() : null, a.Importance);
            Assert.Equal(row.TryGetProperty("unitID", out var u) ? (int?)u.GetInt32() : null, a.UnitId);
            Assert.Equal(row.TryGetProperty("isPositive", out var v) ? (bool?)v.GetBoolean() : null, a.IsPositive);
            if (!row.TryGetProperty("bonusText", out var texts)) { Assert.Null(a.BonusText); continue; }
            Assert.NotNull(a.BonusText); Assert.Equal(texts.EnumerateObject().Count(), a.BonusText.Count);
            foreach (var text in texts.EnumerateObject()) Assert.Equal(text.Value.GetString(), a.BonusText[text.Name]);
        }
    }

    [Fact]
    public async Task RealChildHostAndMcpPreserveOfficialDeclarationsAndDiscoverStrictInputs()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => t!["name"]!.GetValue<string>() == "catalog.traits")!["inputSchema"]!;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(TypeTraits.Version, schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        Assert.Equal(int.MaxValue, schema["properties"]!["typeId"]!["maximum"]!.GetValue<int>());
        Assert.Equal(new[] { "schemaVersion", "typeId" },
            schema["required"]!.AsArray().Select(n => n!.GetValue<string>()));
        // Real source: role + skill, skill only, misc/icon, no bonus/unit, signed negative, no traits.
        foreach (var id in new[] { 582, 587, 3069, 635, 17476, 0, 2889, 3300 })
        {
            var request = new TypeTraitsRequest(TypeTraits.Version, id);
            var expected = JsonSerializer.SerializeToNode(new TypeTraits(Shared.Data).Describe(request),
                FitEvalContract.Json)!;
            Assert.True(JsonNode.DeepEquals(expected, (await host.Query("catalog.traits", request))["result"]));
            var response = await mcp.Tool("catalog.traits", request);
            Assert.True(JsonNode.DeepEquals(expected, response["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(expected,
                JsonNode.Parse(response["content"]![0]!["text"]!.GetValue<string>())));
        }
        var rifter = new TypeTraits(Shared.Data).Describe(new(TypeTraits.Version, 587));
        var skill = Assert.Single(rifter.Traits!.Types!);
        Assert.Equal(3329, skill.SkillTypeId);
        Assert.Equal(new double?[] { 7.5, 10 }, skill.Bonuses.Select(b => b.Bonus));
        Assert.All(skill.Bonuses, b => { Assert.Equal(105, b.UnitId); Assert.Equal(8, b.BonusText!.Count); });
        Assert.False(Shared.Data.Type(0).Published);
        Assert.Null(new TypeTraits(Shared.Data).Describe(new(TypeTraits.Version, 0)).Traits);
    }

    [Fact]
    public async Task MalformedAndUnknownRequestsRejectOnBothRealTransportsIncludingDuplicateMembers()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        var samples = JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "tests/fixtures/type-traits-v1/invalid.json")))!.AsArray();
        foreach (var sample in samples)
        {
            using var document = JsonDocument.Parse(sample!.GetValue<string>());
            var rejected = await host.Query("catalog.traits", document.RootElement);
            Assert.Null(rejected["result"]); Assert.Equal(-32602, rejected["error"]!["code"]!.GetValue<int>());
            var reply = await mcp.Query("tools/call",
                new { name = "catalog.traits", arguments = document.RootElement });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
            else
            {
                Assert.True(reply["result"]!["isError"]!.GetValue<bool>());
                Assert.Equal(-32602, reply["result"]!["structuredContent"]!["code"]!.GetValue<int>());
            }
            var raw = server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"catalog.traits\",\"params\":"
                + document.RootElement.GetRawText() + "}");
            Assert.Equal(-32602, JsonNode.Parse(raw!)!["error"]!["code"]!.GetValue<int>());
        }
    }

    [Fact]
    public async Task ExplicitlySyntheticEmptyMissingZeroFalseAndOrderSurviveImporterBinaryAndBothTransports()
    {
        // Synthetic controls, not claimed as native examples. Source text may be unknown-language markup.
        using var controls = JsonDocument.Parse("""
            [{"_key":1}, {"_key":2,"iconID":0,"roleBonuses":[],"types":[],"miscBonuses":[]},
             {"_key":3,"roleBonuses":[{}, {"importance":0,"bonus":0,"unitID":0,"isPositive":false,"bonusText":{}},
               {"importance":5,"bonus":-12.5,"unitID":999,"isPositive":true,
                "bonusText":{"en":"","zz":"<b>&amp;</b>\r\n"}},
               {"importance":1,"bonusText":{"zh":"原文"}}],
              "types":[{"_key":6,"_value":[]},{"_key":5,"_value":[{"bonus":1}]}]}]
            """);
        var tables = new StaticTables { Types = [.. Enumerable.Range(1, 6).Select(id =>
            new TypeRow(id, 0, 0, false, 0, 0, 0, 0, 0, 0, 0, 0))] };
        using var prefix = new MemoryStream(); StaticFormat.Write(tables, prefix);
        var buffer = new SdeImporter.TraitBuffer([1, 2, 3, 4, 5, 6]);
        foreach (var row in controls.RootElement.EnumerateArray()) buffer.Add(row);
        buffer.CopyTo(tables);
        using var output = new MemoryStream(); StaticFormat.Write(tables, output);
        var bytes = output.ToArray(); var extensionAt = (int)prefix.Length - 12 - 12 - 12 - 28;
        Assert.Equal(prefix.ToArray().AsSpan(0, extensionAt).ToArray(), bytes.AsSpan(0, extensionAt).ToArray());
        var data = StaticData.FromTables(StaticFormat.Read(bytes));
        await using var host = new ScenarioStdioClient(new FittingRpcServer(new FittingSession(data)));
        await using var mcp = new McpStdioClient(host: new NEngine.Mcp.McpServer(new FittingSession(data)));
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var id in new[] { 1, 2, 3, 4 })
        {
            var request = new TypeTraitsRequest(TypeTraits.Version, id);
            var actual = (await host.Query("catalog.traits", request))["result"]!;
            Assert.True(JsonNode.DeepEquals(actual, (await mcp.Tool("catalog.traits", request))["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(new TypeTraits(data).Describe(request),
                FitEvalContract.Json), actual));
        }
        var service = new TypeTraits(data);
        Assert.Null(service.Describe(new(TypeTraits.Version, 4)).Traits);
        Assert.Equal(new(null, null, null, null), service.Describe(new(TypeTraits.Version, 1)).Traits);
        var empty = service.Describe(new(TypeTraits.Version, 2)).Traits!;
        Assert.Equal(0, empty.IconId); Assert.Empty(empty.RoleBonuses!);
        Assert.Empty(empty.Types!); Assert.Empty(empty.MiscBonuses!);
        var traits = service.Describe(new(TypeTraits.Version, 3)).Traits!;
        Assert.Equal(new(0, null, null, null, null, null, null), traits.RoleBonuses![0]);
        var zero = traits.RoleBonuses[1];
        Assert.Equal(0, zero.Bonus); Assert.Equal(0, zero.Importance); Assert.Equal(0, zero.UnitId);
        Assert.False(zero.IsPositive); Assert.Empty(zero.BonusText!); Assert.Empty(zero.Unit!.DisplayName);
        var signed = traits.RoleBonuses[2]; Assert.Equal(-12.5, signed.Bonus); Assert.True(signed.IsPositive);
        Assert.Equal(999, signed.UnitId); Assert.Empty(signed.Unit!.DisplayName);
        Assert.Equal("", signed.BonusText!["en"]); Assert.False(signed.BonusText.ContainsKey("zh"));
        Assert.Equal("<b>&amp;</b>\r\n", signed.BonusText["zz"]);
        Assert.Equal(new int?[] { null, 0, 5, 1 }, traits.RoleBonuses.Select(b => b.Importance));
        Assert.NotNull(traits.Types);
        Assert.Equal(new[] { 6, 5 }, traits.Types.Select(g => g.SkillTypeId));
        Assert.Equal(new[] { 0, 1 }, traits.Types.Select(g => g.DeclarationIndex));
        Assert.Empty(traits.Types[0].Bonuses); Assert.Null(traits.MiscBonuses);
        Assert.Contains("traits extension v1", Assert.Throws<InvalidDataException>(
            () => StaticFormat.Read(bytes.AsSpan(0, extensionAt))).Message);
        bytes[extensionAt + 4] = 99;
        Assert.Contains("traits extension v1",
            Assert.Throws<InvalidDataException>(() => StaticFormat.Read(bytes)).Message);
    }

    [Theory]
    [InlineData("[{\"_key\":1},{\"_key\":1}]")]
    [InlineData("[{\"_key\":999}]")]
    [InlineData("[{\"_key\":1,\"types\":[{\"_key\":999,\"_value\":[]}]}]")]
    [InlineData("[{\"_key\":1,\"types\":[{\"_key\":2,\"_value\":[]},{\"_key\":2,\"_value\":[]}]}]")]
    [InlineData("[{\"_key\":1,\"types\":[{\"_key\":2}]}]")]
    public void ExplicitlySyntheticInvalidIdentitiesAndMissingGroupArraysFailImport(string json)
    {
        using var document = JsonDocument.Parse(json);
        var buffer = new SdeImporter.TraitBuffer([1, 2]);
        Assert.Throws<InvalidDataException>(() =>
        {
            foreach (var row in document.RootElement.EnumerateArray()) buffer.Add(row);
        });
    }
}
