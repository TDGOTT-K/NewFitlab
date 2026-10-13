using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    private static void Error(JsonNode reply, int code)
    { Assert.Null(reply["result"]); Assert.Equal(code, reply["error"]!["code"]!.GetValue<int>()); }

    [Fact]
    public async Task Apply_source_replaces_on_next_tick_retains_memory_and_replays_record()
    {
        await using var client = new ScenarioStdioClient(new FittingRpcServer(new(Shared.Data)));
        var input = Input("module.exports.loop=()=>{Memory.before=(Memory.before||0)+1;};", 4);
        var opened = Result(await client.Query("scenario.open", input));
        var id = opened["sessionId"]!.GetValue<string>();
        Result(await client.Query("scenario.step", new { sessionId = id,
            opId = Guid.NewGuid(), expectedRevision = 0 }));
        Assert.Equal("{\"before\":1}", Result(await client.Query("scenario.observe",
            new { sessionId = id, owner = "red" }))["memory"]!.GetValue<string>());
        var source = Bundle("module.exports.loop=()=>{Memory.replaced=(Memory.replaced||0)+1;};");
        var opId = Guid.NewGuid();
        var applied = Result(await client.Query("scenario.apply", new { sessionId = id, opId,
            expectedRevision = 1, owner = "red", source }));
        Assert.Equal(2, applied["revision"]!.GetValue<int>());
        Assert.True(JsonNode.DeepEquals(applied, Result(await client.Query("scenario.apply", new { sessionId = id,
            opId, expectedRevision = 1, owner = "red", source = Bundle("invalid") }))));
        var second = Result(await client.Query("scenario.step", new { sessionId = id,
            opId = Guid.NewGuid(), expectedRevision = 2 }));
        var replacement = second["records"]![0]!["scriptReplaced"]!.AsArray();
        Assert.Single(replacement);
        Assert.Equal("red", replacement[0]!["owner"]!.GetValue<string>());
        Assert.Equal("{\"before\":1,\"replaced\":1}", Result(await client.Query("scenario.observe",
            new { sessionId = id, owner = "red" }))["memory"]!.GetValue<string>());
        using var file = new ReplayTestFile();
        Result(await client.Query("scenario.export", new { sessionId = id, path = file.Path }));
        var lines = file.Read();
        var hash = replacement[0]!["bundleHash"]!.GetValue<string>();
        Assert.NotNull(lines[0]["bundles"]![hash]);
        file.Verify();
        Result(await client.Query("scenario.close", new { sessionId = id }));
    }

    [Fact]
    public async Task Apply_source_rejections_are_atomic_and_owner_or_bundle_errors_are_cached()
    {
        await using var client = new ScenarioStdioClient(new FittingRpcServer(new(Shared.Data)));
        var opened = Result(await client.Query("scenario.open", Input() with { Scripts = null }));
        var id = opened["sessionId"]!.GetValue<string>();
        var unknown = await client.Query("scenario.apply", new { sessionId = id, opId = Guid.NewGuid(),
            expectedRevision = 0, owner = "unknown", source = Bundle("module.exports.loop=()=>{};") });
        Error(unknown, -32602);
        var malformedOp = Guid.NewGuid();
        var malformed = await client.Query("scenario.apply", new { sessionId = id, opId = malformedOp,
            expectedRevision = 0, owner = "red", source = new Dictionary<string, string> { ["main.js"] = "bad(" } });
        Error(malformed, -32602);
        var retry = await client.Query("scenario.apply", new { sessionId = id, opId = malformedOp,
            expectedRevision = 0, owner = "red", source = Bundle("module.exports.loop=()=>{};") });
        Assert.True(JsonNode.DeepEquals(malformed["error"], retry["error"]));
        var step = Result(await client.Query("scenario.step", new { sessionId = id,
            opId = Guid.NewGuid(), expectedRevision = 0 }));
        Assert.Equal(1, step["tick"]!.GetValue<int>());
        Assert.Empty(step["records"]![0]!["scriptReplaced"]!.AsArray());
        var accepted = Result(await client.Query("scenario.apply", new { sessionId = id, opId = Guid.NewGuid(),
            expectedRevision = 1, owner = "red", source = Bundle("module.exports.loop=()=>{Memory.accepted=1;};") }));
        Assert.Equal(2, accepted["revision"]!.GetValue<int>());
        var next = Result(await client.Query("scenario.step", new { sessionId = id,
            opId = Guid.NewGuid(), expectedRevision = 2 }));
        Assert.Single(next["records"]![0]!["scriptReplaced"]!.AsArray());
        Assert.Equal("{\"accepted\":1}", Result(await client.Query("scenario.observe",
            new { sessionId = id, owner = "red" }))["memory"]!.GetValue<string>());
        Result(await client.Query("scenario.close", new { sessionId = id }));
    }

    [Fact]
    public async Task Repeated_pending_replacements_record_each_bundle_and_run_the_latest()
    {
        await using var client = new ScenarioStdioClient(new FittingRpcServer(new(Shared.Data)));
        var input = Input("module.exports.loop=()=>{Memory.before=1;};", 4);
        var opened = Result(await client.Query("scenario.open", input));
        var id = opened["sessionId"]!.GetValue<string>();
        Result(await client.Query("scenario.step", new { sessionId = id,
            opId = Guid.NewGuid(), expectedRevision = 0 }));
        var firstSource = Bundle("module.exports.loop=()=>{Memory.first=1;};");
        var secondSource = Bundle("module.exports.loop=()=>{Memory.latest=1;};");
        Result(await client.Query("scenario.apply", new { sessionId = id, opId = Guid.NewGuid(),
            expectedRevision = 1, owner = "red", source = firstSource }));
        Result(await client.Query("scenario.apply", new { sessionId = id, opId = Guid.NewGuid(),
            expectedRevision = 2, owner = "red", source = secondSource }));
        var step = Result(await client.Query("scenario.step", new { sessionId = id,
            opId = Guid.NewGuid(), expectedRevision = 3 }));
        var replacements = step["records"]![0]!["scriptReplaced"]!.AsArray();
        Assert.Equal(2, replacements.Count);
        Assert.Equal(ReplayJson.Hash(firstSource), replacements[0]!["bundleHash"]!.GetValue<string>());
        Assert.Equal(ReplayJson.Hash(secondSource), replacements[1]!["bundleHash"]!.GetValue<string>());
        Assert.Equal("{\"before\":1,\"latest\":1}", Result(await client.Query("scenario.observe",
            new { sessionId = id, owner = "red" }))["memory"]!.GetValue<string>());
        using var file = new ReplayTestFile();
        Result(await client.Query("scenario.export", new { sessionId = id, path = file.Path }));
        Assert.Equal(3, file.Read()[0]["bundles"]!.AsObject().Count);
        file.Verify();
        Result(await client.Query("scenario.close", new { sessionId = id }));
    }
}
