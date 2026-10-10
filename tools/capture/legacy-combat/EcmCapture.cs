using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

// Cold projection only: all draws, application and expiry come from the unchanged frozen simulation.
internal static class EcmCapture
{
    public static void Observe(WorldState world, ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "retryAtUs"] = ability.Retry?.RetryAtUs ?? -1;
        var attempt = world.EcmAttempts.LastOrDefault(a => a.SourceId == ship.Id && a.AbilityId == ability.Id);
        var roll = attempt?.Roll;
        var sample = roll?.Ecm;
        stats[path + "ecm/timeUs"] = sample?.TimeUs ?? -1;
        stats[path + "ecm/chance"] = roll?.Chance ?? 0;
        stats[path + "ecm/sample"] = roll?.Sample ?? 0;
        stats[path + "ecm/applied"] = roll?.Applied == true ? 1 : 0;
        stats[path + "ecm/jamStrength"] = sample?.JamStrength ?? 0;
        stats[path + "ecm/sensorStrength"] = sample?.SensorStrength ?? 0;
        stats[path + "ecm/rangeMultiplier"] = sample?.Geometry.RangeMultiplier ?? 0;
        var effect = world.Effects.SingleOrDefault(e => e.Id == roll?.EffectId);
        stats[path + "ecm/expiresAtUs"] = effect?.ExpiresAtUs ?? -1;
        stats[path + "ecm/active"] = effect?.Status == "active" ? 1 : 0;
    }

    public static void Fits(JsonNode output, JsonElement setup, EveBattleRequest request, SdeStore store)
    {
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            var id = ship!["id"]!.GetValue<string>();
            ship["ecmEft"] = setup.GetProperty("ecmFits").GetProperty(id).GetString();
            var items = request.Participants.Single(p => p.Id == id).Fit.Items
                .Where(item => store.Read("typeDogma", item.TypeId).GetProperty("dogmaEffects").EnumerateArray()
                    .Any(e => e.GetProperty("effectID").GetInt32() == 13)).ToArray();
            foreach (var module in ship["modules"]!.AsArray())
                module!["fitPath"] = "med:" + Array.FindIndex(items,
                    item => item.Id == module["id"]!.GetValue<string>());
        }
    }
}
