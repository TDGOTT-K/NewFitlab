using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Scripting;

/// <summary>Inspect the real production isolate without parsing or duplicating its bootstrap.</summary>
internal static class ScriptApiProbe
{
    internal static JsonNode Capture(string snapshot, string extra = "")
    {
        using var baseline = new ScriptOwner(
            "let memory=Object.getOwnPropertyNames(globalThis);function loop(){}", new(Speed: 0.01));
        var standard = baseline.Tick();
        if (standard.Limited || standard.Serialized is null)
            throw new InvalidOperationException("Baseline isolate failed: " + standard.Error);
        var source = "const standard=new Set(" + standard.Serialized + ");\n"
            + "module.exports.loop=()=>{" + extra + Inspection + "};";
        using var owner = new ScenarioScript(JsonSerializer.Serialize(new Dictionary<string, string>
            { ["main.js"] = source }), 17, 0.01);
        var tick = owner.Tick(snapshot);
        if (tick.Limited || tick.Serialized is null)
            throw new InvalidOperationException("API probe failed: " + tick.Error);
        var output = JsonNode.Parse(tick.Serialized)!;
        if (output["fault"] is not null) throw new InvalidOperationException(output["fault"]!.ToString());
        return JsonNode.Parse(output["memory"]!.GetValue<string>())!;
    }

    private const string Inspection = """
        const describe = value => {
          if (value === null) return {kind:'null'};
          const kind=typeof value;
          if (kind === 'function') return {kind,arity:value.length};
          if (Array.isArray(value)) return {kind:'array',items:value.map(describe)};
          if (kind !== 'object') return {kind,value};
          return {kind,members:Object.fromEntries(Object.getOwnPropertyNames(value)
            .map(key=>[key,describe(value[key])]))};
        };
        const names=Object.getOwnPropertyNames(globalThis)
          .filter(key=>(!standard.has(key) || key==='console')
            && key!=='__scenario');
        const visible=Object.values(Game.systems).flatMap(system=>system.find());
        RawMemory.set(JSON.stringify({globals:{kind:'object',members:Object.fromEntries(names
          .map(key=>[key,describe(globalThis[key])]))},
          visible:visible.map(ship=>describe(Game.getObjectById(ship.id)))}));
        """;
}
