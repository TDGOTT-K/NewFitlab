using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;

internal static class ReloadCapture
{
    public static void Observe(WorldState world, Simulation simulation, ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        var graph = world.FittingGraphs[ship.Id].Snapshot.Graph;
        var module = graph.Items.Single(i => i.Id == "module." + ability.Id);
        stats[path + "chargeTypeId"] = graph.Items.Single(i => i.Id == module.OtherId).TypeId;
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "reserve"] = ability.Reload.Reserve;
        stats[path + "reserved"] = ability.Reload.Reserved;
        stats[path + "reloadStartedAtUs"] = ability.Reload.StartedAtUs ?? -1;
        stats[path + "reloadDueUs"] = ability.Reload.DueAtUs ?? -1;
        stats[path + "consumed"] = AmmunitionSystem.Consumed(ability);
        stats[path + "capacity"] = ability.ReloadSettings!.Capacity;
        stats[path + "reloadDurationUs"] = ability.ReloadSettings.DurationUs;
        stats[path + "lastShotAtUs"] = simulation.Events.LastOrDefault(e => e.Kind == "TurretResolved"
            && e.SourceId == ship.Id && e.EntityId == ability.Id)?.TimeUs ?? -1;
    }

    public static void Fits(JsonNode output, JsonElement setup)
    {
        output["input"]!["reloadCommands"] = JsonNode.Parse(setup.GetProperty("reloadCommands").GetRawText());
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            ship!["reloadEft"] = setup.GetProperty("reloadFits")
                .GetProperty(ship["id"]!.GetValue<string>()).GetString();
            foreach (var module in ship["modules"]!.AsArray()) module!["fitPath"] = "high:0";
        }
    }
}

sealed class ReloadController(JsonElement commands) : IController
{
    public Decision Decide(Observation observation, string memory) => new("{}", commands.EnumerateArray()
        .Where(c => c.GetProperty("timeUs").GetInt64() == observation.TimeUs)
        .Select(c => new Intent
        {
            Kind = c.GetProperty("kind").GetString() == "reload" ? "ReloadAbility" : "ActivateAbility",
            EntityId = c.GetProperty("ship").GetString()!, AbilityId = c.GetProperty("module").GetString(),
            TargetId = c.TryGetProperty("target", out var target) ? target.GetString() : null,
            ObservedRevision = observation.Revision, CommandId = "reload-case-" + observation.TimeUs,
        }).ToList());
}
