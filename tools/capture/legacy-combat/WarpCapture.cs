using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

// Reads genuine unchanged frozen effect state and fitted source capabilities.
internal static class WarpCapture
{
    public static void Observe(WorldState world, ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "retryAtUs"] = ability.Retry?.RetryAtUs ?? -1;
        var effects = world.Effects.Where(e => e.SourceId == ship.Id && e.AbilityId == ability.Id).ToArray();
        var effect = effects.LastOrDefault();
        stats[path + "warp/activeEffects"] = effects.Count(e => e.Status == "active");
        stats[path + "warp/expiresAtUs"] = effect?.ExpiresAtUs ?? -1;
        stats[path + "warp/strength"] = effect?.WarpStrength ?? 0;
    }

    public static void Fits(JsonNode output, JsonElement setup, EveBattleRequest request, SdeStore store)
    {
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            var id = ship!["id"]!.GetValue<string>();
            ship["warpEft"] = setup.GetProperty("warpFits").GetProperty(id).GetString();
            var compiled = new EveFitting(store).Compile(request.Participants.Single(p => p.Id == id).Fit);
            foreach (var module in ship["modules"]!.AsArray())
            {
                var p = compiled.Analysis.WarpDisruption[module!["id"]!.GetValue<string>()];
                module["fitPath"] = "med:0";
                module["stopAtUs"] = setup.GetProperty("stopAtUs").GetInt64();
                module["warp"] = JsonSerializer.SerializeToNode(new { strength = p.Strength });
            }
        }
    }
}
