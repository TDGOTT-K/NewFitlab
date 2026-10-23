using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class PreparedScriptEntryTests
{
    [Fact]
    public void Primitive_transfer_keeps_raw_memory_and_literal_order_numbers_and_prototypes()
    {
        const string source = """
            module.exports.loop=()=>{const e=Game.events[0];Memory={rawCodes:Array.from(
              {length:RawMemory.get().length},(_,i)=>RawMemory.get().charCodeAt(i)),keys:Object.keys(e),
              proto:Object.hasOwn(e,'__proto__'),inherited:e.marker,negativeZero:Object.is(e.zero,-0),
              large:e.large,small:e.small,text:e.text};};
            """;
        using var script = Create(source);
        var raw = "\0\r\n\t\"\\银河🌌\ud800";
        script.Commit(raw);
        var output = script.Tick("""
            {"time":0,"owner":"red","ships":[],"events":[{"z":0,"10":10,"2":2,
            "__proto__":{"marker":17},"zero":-0,"large":9007199254740993,"small":1E-200,"text":"银河🌌"}]}
            """);
        Assert.False(output.Limited);
        Assert.Null(output.Error);
        var memory = JsonNode.Parse(JsonNode.Parse(output.Serialized!)!["memory"]!.GetValue<string>())!;
        Assert.Equal(raw.Select(c => (int)c), memory["rawCodes"]!.AsArray().Select(v => v!.GetValue<int>()));
        Assert.Equal("[\"2\",\"10\",\"z\",\"zero\",\"large\",\"small\",\"text\"]",
            memory["keys"]!.ToJsonString());
        Assert.False(memory["proto"]!.GetValue<bool>());
        Assert.Equal(17, memory["inherited"]!.GetValue<int>());
        Assert.True(memory["negativeZero"]!.GetValue<bool>());
        Assert.Equal(9007199254740992d, memory["large"]!.GetValue<double>());
        Assert.Equal(1E-200, memory["small"]!.GetValue<double>());
        Assert.Equal("银河🌌", memory["text"]!.GetValue<string>());
    }

    [Fact]
    public void Captured_entry_intrinsics_survive_player_overrides_and_keep_retained_snapshots_readonly()
    {
        using var script = Create("""
            let previous;
            module.exports.loop=()=>{Memory={now:Game.time,old:previous?.time ?? null,
              frozen:Object.isFrozen(Game.events[0]),marker:Game.events[0].marker ?? null};previous=Game;
              JSON.parse=()=>{throw Error('player parse');};eval=()=>{throw Error('player eval');};
              String.prototype.includes=()=>{throw Error('player includes');};};
            """);
        var first = script.Tick("{\"time\":1,\"owner\":\"red\",\"ships\":[],\"events\":[{}]}");
        Assert.Null(first.Error);
        var second = script.Tick("""
            {"time":2,"owner":"red","ships":[],"events":[{"__proto__":{"marker":7}}]}
            """);
        Assert.False(second.Limited);
        Assert.Null(second.Error);
        Assert.Equal("{\"now\":2,\"old\":1,\"frozen\":true,\"marker\":7}",
            JsonNode.Parse(second.Serialized!)!["memory"]!.GetValue<string>());
    }

    private static ScenarioScript Create(string source) => new(System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(
        new Dictionary<string, string> { ["main.js"] = source })), 17, 0.01);
}
