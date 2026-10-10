using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

// Read native frozen fitted/live capabilities and lifecycle; no collector-side speed calculation.
internal static class WebCapture
{
    public static void Ship(ShipState ship, string path, IDictionary<string, double> stats)
    {
        stats[path + "web/fittedMaxSpeed"] = ship.MaxSpeed;
        stats[path + "web/maxSpeed"] = ship.Capabilities!.MaxSpeed;
        stats[path + "web/nativeMaxSpeed"] = ship.Capabilities.NativeGraphTraces!["ship/37"].Value;
    }

    public static void Observe(WorldState world, ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        var p = ship.Capabilities!.Abilities[ability.Id];
        var effect = world.Effects.LastOrDefault(e => e.SourceId == ship.Id && e.AbilityId == ability.Id);
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "retryAtUs"] = ability.Retry?.RetryAtUs ?? -1;
        stats[path + "web/sourcePercent"] = p.NativeEffects!.Single(e => e.Channel == EffectChannel.MaxSpeed).Percent;
        stats[path + "web/cycleUs"] = p.CycleUs;
        stats[path + "web/capacitorCost"] = p.CapacitorCost;
        stats[path + "web/range"] = p.Range;
        stats[path + "web/percent"] = effect?.Percent ?? 0;
        stats[path + "web/startedAtUs"] = effect?.StartedAtUs ?? -1;
        stats[path + "web/expiresAtUs"] = effect?.ExpiresAtUs ?? -1;
        stats[path + "web/active"] = effect?.Status == "active" ? 1 : 0;
    }

    public static void Fits(JsonNode output, JsonElement setup, EveBattleRequest request, SdeStore store)
    {
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            var id = ship!["id"]!.GetValue<string>();
            ship["webEft"] = setup.GetProperty("webFits").GetProperty(id).GetString();
            var items = request.Participants.Single(p => p.Id == id).Fit.Items;
            var fitted = items.Where(item => store.Read("typeDogma", item.TypeId)
                .GetProperty("dogmaEffects").EnumerateArray()
                .Any(e => e.GetProperty("effectID").GetInt32() == 13)).ToArray();
            foreach (var module in ship["modules"]!.AsArray())
            {
                module!["fitPath"] = "med:" + Array.FindIndex(fitted,
                    item => item.Id == module["id"]!.GetValue<string>());
                module["stopAtUs"] = setup.GetProperty("stopAtUs").GetInt64();
            }
        }
    }
}
