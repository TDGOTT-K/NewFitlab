using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

// Only project frozen runtime capabilities; no repair or recharge answers are calculated here.
internal static class RepairCapture
{
    public static void Observe(ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        var p = ship.Capabilities!.Abilities[ability.Id];
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "retryAtUs"] = ability.Retry?.RetryAtUs ?? -1;
        stats[path + "repair/amount"] = p.RepairAmount!.Value;
        stats[path + "repair/cycleUs"] = p.CycleUs;
        stats[path + "repair/capacitorCost"] = p.CapacitorCost;
        stats[path + "repair/range"] = p.Range;
        stats[path + "repair/falloff"] = ability.Repair!.FalloffMeters ?? 0;
    }

    public static void Fits(JsonNode output, JsonElement setup, EveBattleRequest request, SdeStore store)
    {
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            var id = ship!["id"]!.GetValue<string>();
            ship["repairEft"] = setup.GetProperty("repairFits").GetProperty(id).GetString();
            var fitted = request.Participants.Single(p => p.Id == id).Fit.Items
                .Where(item => store.Read("typeDogma", item.TypeId)
                    .GetProperty("dogmaEffects").EnumerateArray()
                    .Any(e => e.GetProperty("effectID").GetInt32() == 12)).ToArray();
            foreach (var module in ship["modules"]!.AsArray())
                module!["fitPath"] = "high:" + Array.FindIndex(fitted,
                    item => item.Id == module["id"]!.GetValue<string>());
        }
    }
}
