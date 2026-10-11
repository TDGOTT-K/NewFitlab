using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

internal static class RemoteCapacitorCapture
{
    public static void Ship(WorldState world, ShipState ship, string path, IDictionary<string, double> stats)
    {
        stats[path + "capacitorCapacity"] = ship.CapacitorRecharge!.Capacity;
        foreach (var target in world.Ships)
            stats[path + "locks/" + target.Id] = ship.CompletedLocks.Contains(target.Id) ? 1 : 0;
    }

    public static void Observe(WorldState world, Simulation simulation, ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        var p = ship.Capabilities!.Abilities[ability.Id];
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "retryAtUs"] = ability.Retry?.RetryAtUs ?? -1;
        stats[path + "sourceAmount"] = p.Energy!.Amount;
        stats[path + "cycleUs"] = p.CycleUs;
        stats[path + "capacitorCost"] = p.CapacitorCost;
        stats[path + "range"] = p.Range;
        var target = world.Ships.Single(s => s.Id == ability.TargetId);
        stats[path + "distance"] = (ship.Position - target.Position).Length();
        var e = simulation.Events.LastOrDefault(e => e.Kind == "EnergyResolved"
            && e.SourceId == ship.Id && e.EntityId == ability.Id);
        var energy = e?.Energy;
        stats[path + "energy/timeUs"] = e?.TimeUs ?? -1;
        stats[path + "energy/requested"] = energy?.Requested ?? 0;
        stats[path + "energy/applied"] = energy?.Applied ?? 0;
        stats[path + "energy/sourceBefore"] = energy?.SourceBefore ?? 0;
        stats[path + "energy/sourceAfter"] = energy?.SourceAfter ?? 0;
        stats[path + "energy/targetBefore"] = energy?.TargetBefore ?? 0;
        stats[path + "energy/targetAfter"] = energy?.TargetAfter ?? 0;
        stats[path + "energy/rangeMultiplier"] = energy?.Inputs!.Range!.Multiplier ?? 0;
    }

    public static void Fits(JsonNode output, JsonElement setup, EveBattleRequest request, SdeStore store)
    {
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            var id = ship!["id"]!.GetValue<string>();
            ship["remoteCapacitorEft"] = setup.GetProperty("remoteCapacitorFits").GetProperty(id).GetString();
            var items = request.Participants.Single(p => p.Id == id).Fit.Items
                .Where(item => store.Read("typeDogma", item.TypeId).GetProperty("dogmaEffects").EnumerateArray()
                    .Any(e => e.GetProperty("effectID").GetInt32() == 12)).ToArray();
            foreach (var module in ship["modules"]!.AsArray())
                module!["fitPath"] = "high:" + Array.FindIndex(items,
                    item => item.Id == module["id"]!.GetValue<string>());
        }
    }
}
