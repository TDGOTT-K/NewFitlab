using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

// Observations only: the unchanged frozen engine owns fitting, effects and targeting.
internal static class DampCapture
{
    public static void Ship(WorldState world, ShipState ship, string path, IDictionary<string, double> stats)
    {
        var other = world.Ships.Single(s => s.Id != ship.Id);
        stats[path + "lockRange"] = ship.Capabilities!.LockRange;
        stats[path + "scanResolution"] = ship.Capabilities.ScanResolutionMm!.Value;
        stats[path + "dampMultiplier"] = ship.SensorDampeningReceiver!.StrengthMultiplier;
        stats[path + "lockAllowed"] = EffectSystem.LockFailure(world, ship, other) is null ? 1 : 0;
        stats[path + "lockDurationSeconds"] = TargetLocking.Sample(ship, other).DurationSeconds;
    }

    public static void Observe(WorldState world, ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "retryAtUs"] = ability.Retry?.RetryAtUs ?? -1;
        foreach (var channel in new[] { EffectChannel.LockRange, EffectChannel.ScanResolution })
        {
            var effect = world.Effects.LastOrDefault(e => e.SourceId == ship.Id
                && e.AbilityId == ability.Id && e.Channel == channel);
            var key = path + "damp/" + channel + "/";
            stats[key + "sourcePercent"] = ability.Effects.Single(e => e.Channel == channel).Percent;
            stats[key + "startedAtUs"] = effect?.StartedAtUs ?? -1;
            stats[key + "expiresAtUs"] = effect?.ExpiresAtUs ?? -1;
            stats[key + "active"] = effect?.Status == "active" ? 1 : 0;
            stats[key + "percent"] = effect?.Percent ?? 0;
        }
    }

    public static void Fits(JsonNode output, JsonElement setup, EveBattleRequest request, SdeStore store)
    {
        output["input"]!["dampStopAtUs"] = setup.GetProperty("stopAtUs").GetInt64();
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            var id = ship!["id"]!.GetValue<string>();
            ship["dampEft"] = setup.GetProperty("dampFits").GetProperty(id).GetString();
            var items = request.Participants.Single(p => p.Id == id).Fit.Items
                .Where(item => store.Read("typeDogma", item.TypeId).GetProperty("dogmaEffects").EnumerateArray()
                    .Any(e => e.GetProperty("effectID").GetInt32() == 13)).ToArray();
            foreach (var module in ship["modules"]!.AsArray())
                module!["fitPath"] = "med:" + Array.FindIndex(items,
                    item => item.Id == module["id"]!.GetValue<string>());
        }
    }
}

sealed class DampController(long stopAtUs) : IController
{
    public Decision Decide(Observation observation, string memory) => new("{}", observation.TimeUs == stopAtUs
        ? [new Intent { Kind = "DeactivateAbility", EntityId = "alpha", AbilityId = "eft-3",
            ObservedRevision = observation.Revision, CommandId = "damp-stop" }] : []);
}
