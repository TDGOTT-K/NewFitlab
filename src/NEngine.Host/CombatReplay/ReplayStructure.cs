using System.Text.Json;

namespace NEngine.Host.CombatReplay;

/// <summary>Checks recorded lifecycle facts independently of regenerated output.</summary>
internal sealed class ReplayStructure
{
    private readonly HashSet<string> known = new(StringComparer.Ordinal);
    private readonly HashSet<string> present = new(StringComparer.Ordinal);
    private readonly HashSet<string> ships = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> children = new(StringComparer.Ordinal);
    private readonly HashSet<string> recalled = new(StringComparer.Ordinal);
    private long sequence = -1;

    internal ReplayStructure(ReplayManifest manifest)
    {
        foreach (var entity in manifest.Entities)
        {
            known.Add(entity.Id); present.Add(entity.Id);
            if (entity.Kind == "ship") ships.Add(entity.Id);
        }
    }

    internal void Check(JsonElement frame, int tick)
    {
        if (frame.GetProperty("tick").GetInt32() != tick) Fail("frame.tick");
        var time = tick * CombatRuleSet.TickUs;
        if (frame.GetProperty("timeUs").GetInt64() != time) Fail("frame.timeUs");
        var i = 0;
        foreach (var fact in frame.GetProperty("events").EnumerateArray())
        {
            var path = "frame.events[" + i++ + "]";
            var next = fact.GetProperty("seq").GetInt64();
            if (next <= sequence) Fail(path + ".seq");
            sequence = next;
            var at = fact.GetProperty("timeUs").GetInt64();
            if (at < (tick == 0 ? 0 : time - CombatRuleSet.TickUs + 1) || at > time)
                Fail(path + ".timeUs");
            Coordinates(fact, path);
            switch (fact.GetProperty("kind").GetString())
            {
                case "spawned":
                    var info = fact.GetProperty("entity");
                    var id = info.GetProperty("id").GetString()!;
                    if (!known.Add(id))
                    {
                        if (!recalled.Remove(id) || info.GetProperty("kind").GetString() != "drone"
                            || !children.TryGetValue(id, out var original) || original != info.GetRawText())
                            Fail(path + ".entity.id");
                    }
                    else children.Add(id, info.GetRawText());
                    if (!present.Add(id)) Fail(path + ".entity.id");
                    break;
                case "despawned":
                    var gone = fact.GetProperty("entityId").GetString()!;
                    if (ships.Contains(gone) || !present.Remove(gone)) Fail(path + ".entityId");
                    if (fact.GetProperty("reason").GetString() is "recalled" or "docked") recalled.Add(gone);
                    break;
            }
        }
        var observed = new HashSet<string>(StringComparer.Ordinal);
        i = 0;
        foreach (var entity in frame.GetProperty("entities").EnumerateArray())
        {
            var path = "frame.entities[" + i++ + "]";
            var id = entity.GetProperty("id").GetString()!;
            if (!present.Contains(id) || !observed.Add(id)) Fail(path + ".id");
            Coordinates(entity, path);
        }
        foreach (var id in present)
            if (!observed.Contains(id)) Fail("frame.entities");
    }

    private static void Coordinates(JsonElement element, string path)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name is not ("pos" or "vel" or "heading" or "origin" or "impact")) continue;
            var vector = property.Value;
            var child = path + "." + property.Name;
            if (vector.ValueKind != JsonValueKind.Array || vector.GetArrayLength() != 3) Fail(child);
            for (var i = 0; i < 3; i++)
                if (vector[i].ValueKind != JsonValueKind.Number || !double.IsFinite(vector[i].GetDouble()))
                    Fail(child + "[" + i + "]");
        }
    }

    private static void Fail(string path) => throw new ScenarioFault("INVALID_REPLAY", path);
}
