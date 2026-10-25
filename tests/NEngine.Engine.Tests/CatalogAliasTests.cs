using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CatalogAliasTests
{
    private static string Root => ScenarioStdioClient.Root;
    private static JsonNode Fixture => JsonNode.Parse(File.ReadAllText(
        Path.Join(Root, "tests/fixtures/catalog-alias/conformance.json")))!;

    [Fact]
    public void PortConformsToActualGuiConverterAcrossFullDictionaryCorpusAndPhraseVectors()
    {
        var converter = OpenCcConverter.Traditional;
        var fixture = Fixture;
        foreach (var dictionary in fixture["dictionaries"]!.AsArray())
            Assert.Equal((string)dictionary!["sha256"]!, Convert.ToHexStringLower(SHA256.HashData(
                Encoding.UTF8.GetBytes(OpenCcConverter.DictionaryText((string)dictionary["key"]!)
                    .Replace("\r\n", "\n", StringComparison.Ordinal)))));
        foreach (var pair in fixture["vectors"]!.AsArray())
            Assert.Equal((string)pair![1]!, converter.Convert((string)pair[0]!));
        var words = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var key in new[] { "s", "c", "h", "p", "N", "L" })
            foreach (var entry in OpenCcConverter.DictionaryText(key)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries))
                foreach (var word in entry.TrimEnd('\r').Split(' ').Take(2)) words.Add(word);
        var corpus = new StringBuilder();
        foreach (var word in words) corpus.Append(word).Append('\t').Append(converter.Convert(word)).Append('\n');
        Assert.Equal((int)fixture["corpusCount"]!, words.Count);
        Assert.Equal((string)fixture["corpusSha256"]!,
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(corpus.ToString()))));
    }

    [Theory]
    [InlineData("serve")]
    [InlineData("mcp")]
    public async Task RealStdioKeepsSixLanguagesIdsWhitespaceAndAliasContainsPrefix(string mode)
    {
        await using var client = Start(mode);
        if (mode == "mcp") await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var type = (await Call(client, mode, "catalog.type", new { typeId = 587 }))["type"]!;
        foreach (var name in type["names"]!.AsObject().Select(p => (string)p.Value!).Append("裂谷級"))
            foreach (var prefix in new[] { false, true })
            {
                var result = await Call(client, mode, "catalog.search", new { query = name, prefix, limit = 500 });
                Assert.Single(result["types"]!.AsArray(), t => (int)t!["typeId"]! == 587);
            }
        foreach (var query in new[] { "rIfTeR", "裂谷", "裂谷級" })
            Assert.Contains((await Call(client, mode, "catalog.search", new { query }))["types"]!.AsArray(),
                t => JsonNode.DeepEquals(t, type));
        Assert.Empty((await Call(client, mode, "catalog.search", new { query = " Rifter " }))["types"]!.AsArray());
        foreach (var request in new[] { new { query = "裂谷級", groupId = 999999 },
            new { query = "裂谷級", groupId = -1 } })
            Assert.Equal(0, (int)(await Call(client, mode, "catalog.search", request))["total"]!);
    }

    [Theory]
    [InlineData("serve")]
    [InlineData("mcp")]
    public async Task IsolatedSyntheticStdioProvesCollisionsMissingEmptyFallbackFiltersAndEveryPage(string mode)
    {
        var path = Path.Join(Path.GetTempPath(), $"catalog-alias-{Guid.NewGuid():N}.bin");
        var tables = Synthetic();
        using (var file = File.Create(path)) StaticFormat.Write(tables, file);
        try
        {
            await using var client = Start(mode, path);
            if (mode == "mcp") await client.Query("initialize", new { protocolVersion = "2025-06-18" });
            foreach (var prefix in new[] { false, true })
            {
                var request = new CatalogSearchRequest("頭髮", prefix, PublishedOnly: false, Limit: 500);
                var all = await Call(client, mode, "catalog.search", request);
                Assert.Equal(new[] { 2, 3, 7, 8, 1 }, Ids(all));
                Assert.Equal(5, (int)all["total"]!);
                var accumulated = new List<int>();
                for (var offset = 0; offset < 7; offset++)
                {
                    var page = await Call(client, mode, "catalog.search", request with { Offset = offset, Limit = 1 });
                    Assert.Equal(5, (int)page["total"]!); Assert.Equal(offset, (int)page["offset"]!);
                    Assert.Equal(Ids(all).Skip(offset).Take(1), Ids(page));
                    accumulated.AddRange(Ids(page));
                }
                Assert.Equal(Ids(all), accumulated); Assert.Equal(5, accumulated.Distinct().Count());
                Assert.Equal(new[] { 2, 3, 7, 1 }, Ids(await Call(client, mode, "catalog.search",
                    request with { PublishedOnly = true })));
                Assert.Equal(new[] { 2, 3, 1 }, Ids(await Call(client, mode, "catalog.search",
                    request with { GroupId = 10, CategoryId = 6, PublishedOnly = true })));
            }
            foreach (var query in new[] { "英語發展", "日文發展", "TopOnly", "Zulu" })
                Assert.Empty(Ids(await Call(client, mode, "catalog.search", new { query, publishedOnly = false })));
            foreach (var query in new[] { "英語发展", "日文发展", "Latin ABC" })
                Assert.NotEmpty(Ids(await Call(client, mode, "catalog.search", new { query, publishedOnly = false })));
            Assert.Equal(new[] { 1 }, Ids(await Call(client, mode, "catalog.search", new { query = "頭髮發展" })));
            Assert.Equal(new[] { 1 }, Ids(await Call(client, mode, "catalog.search",
                new { query = "發展", prefix = false })));
            Assert.Empty(Ids(await Call(client, mode, "catalog.search", new { query = "發展", prefix = true })));
            var catalog = new FittingCatalog(StaticData.FromTables(tables));
            var unfiltered = catalog.Search(new(PublishedOnly: false));
            Assert.Equal(8, unfiltered.Total);
            Assert.False(unfiltered.Types.Single(t => t.TypeId == 4).Names.ContainsKey("zh"));
            Assert.Equal("", unfiltered.Types.Single(t => t.TypeId == 5).Names["zh"]);
            Assert.Equal("", unfiltered.Types.Single(t => t.TypeId == 5).Names["en"]);
            Assert.False(unfiltered.Types.Single(t => t.TypeId == 1).Names.ContainsKey("en"));
            Assert.Empty(catalog.Search(new(" 頭髮", PublishedOnly: false)).Types);
        }
        finally { File.Delete(path); }
    }

    private static int[] Ids(JsonNode page)
        => page["types"]!.AsArray().Select(t => (int)t!["typeId"]!).ToArray();

    private static async Task<JsonNode> Call(ScenarioStdioClient client, string mode, string method, object request)
    {
        var response = await client.Query(mode == "serve" ? method : "tools/call", mode == "serve" ? request
            : new { name = method, arguments = request });
        Assert.Null(response["error"]);
        var result = response["result"]!;
        if (mode == "serve") return result;
        Assert.True(JsonNode.DeepEquals(result["structuredContent"],
            JsonNode.Parse((string)result["content"]![0]!["text"]!)));
        return result["structuredContent"]!;
    }

    private static ScenarioStdioClient Start(string mode, string? data = null)
    {
        var start = new ProcessStartInfo(Path.Join(Environment.GetEnvironmentVariable("DOTNET_ROOT")!,
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"))
        { WorkingDirectory = Root, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(Path.Join(Root, "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"));
        start.ArgumentList.Add(mode); start.ArgumentList.Add("--stdio");
        if (data is not null) start.Environment[StaticData.PathVariable] = data;
        return new(Process.Start(start)!);
    }

    private static StaticTables Synthetic()
    {
        // Explicit isolated synthetic records: no real SDE names or results are overwritten.
        var tables = new StaticTables { Build = 3503375, SourceSha256 = "isolated-synthetic-catalog-alias" };
        var bytes = new List<byte>(); var rows = new List<LocalizedNameRow>(); var types = new List<TypeRow>();
        (int Start, int Length) Text(string text)
        { var start = bytes.Count; bytes.AddRange(Encoding.UTF8.GetBytes(text)); return (start, bytes.Count - start); }
        string[] english = ["Zulu", "alpha", "ALPHA", "英語发展", "Empty", "Latin ABC", "Other", "Unpublished"];
        string?[] chinese = ["头发发展", "頭髮", "头发", null, "", "Latin ABC", "头发", "头发"];
        for (var i = 0; i < english.Length; i++)
        {
            var name = Text(i == 5 ? "TopOnly" : english[i]);
            types.Add(new(i + 1, i == 6 ? 11 : 10, i == 6 ? 7 : 6, i != 7, 0, 0, 0, 0, 0, 0,
                name.Start, name.Length));
            var en = Text(i == 4 ? "" : english[i]);
            if (i != 0) rows.Add(new(SdeNameKind.Type, i + 1, SdeLanguage.En, en.Start, en.Length));
            if (chinese[i] is { } zh)
            { var text = Text(zh); rows.Add(new(SdeNameKind.Type, i + 1, SdeLanguage.Zh, text.Start, text.Length)); }
            var ja = Text("日文发展"); rows.Add(new(SdeNameKind.Type, i + 1, SdeLanguage.Ja, ja.Start, ja.Length));
        }
        tables.Types = types.ToArray(); tables.LocalizedNames = rows.ToArray(); tables.Names = bytes.ToArray();
        return tables;
    }
}
