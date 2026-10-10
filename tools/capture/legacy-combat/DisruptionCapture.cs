using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

// Projection of actual frozen capabilities and effects, never collector-side numerical answers.
internal static class DisruptionCapture
{
    public static void Ship(ShipState ship, string path, IDictionary<string, double> stats)
    {
        foreach (var ability in ship.Abilities.Where(a => a.Turret is not null))
        {
            var p = ship.Capabilities!.Abilities[ability.Id];
            stats[path + "turrets/" + ability.Id + "/tracking"] = p.Turret!.Tracking;
            stats[path + "turrets/" + ability.Id + "/optimal"] = p.Range;
            stats[path + "turrets/" + ability.Id + "/falloff"] = p.Turret.FalloffMeters;
        }
    }

    public static void Observe(WorldState world, ShipState ship, AbilityState ability,
        string path, IDictionary<string, double> stats)
    {
        stats[path + "active"] = ability.Active ? 1 : 0;
        stats[path + "retryAtUs"] = ability.Retry?.RetryAtUs ?? -1;
        if (ability.Turret is not null)
        {
            stats[path + "ammo"] = ability.Ammo;
            return;
        }
        var effects = world.Effects.Where(e => e.SourceId == ship.Id && e.AbilityId == ability.Id).ToArray();
        stats[path + "disruption/activeChannels"] = effects.Count(e => e.Status == "active");
        stats[path + "disruption/expiresAtUs"] = effects.Select(e => e.ExpiresAtUs).DefaultIfEmpty(-1).Max();
        foreach (var channel in new[] { EffectChannel.TurretTracking, EffectChannel.TurretOptimal,
            EffectChannel.TurretFalloff })
        {
            var effect = effects.LastOrDefault(e => e.Channel == channel);
            var name = channel == EffectChannel.TurretTracking ? "tracking"
                : channel == EffectChannel.TurretOptimal ? "optimal" : "falloff";
            stats[path + "disruption/" + name + "Percent"] = effect?.Percent ?? 0;
            stats[path + "disruption/" + name + "EffectivePercent"] = effect is null ? 0
                : RangedEffects.Sample(world, effect)!.EffectivePercent;
        }
    }

    public static void Fits(JsonNode output, JsonElement setup, EveBattleRequest request, SdeStore store)
    {
        foreach (var ship in output["input"]!["ships"]!.AsArray())
        {
            var id = ship!["id"]!.GetValue<string>();
            ship["disruptionEft"] = setup.GetProperty("disruptionFits").GetProperty(id).GetString();
            var items = request.Participants.Single(p => p.Id == id).Fit.Items;
            foreach (var module in ship["modules"]!.AsArray())
            {
                var rack = module!["kind"]!.GetValue<string>() == "turret" ? 12 : 13;
                var fitted = items.Where(item => store.Read("typeDogma", item.TypeId)
                    .GetProperty("dogmaEffects").EnumerateArray()
                    .Any(e => e.GetProperty("effectID").GetInt32() == rack)).ToArray();
                module["fitPath"] = (rack == 12 ? "high:" : "med:") + Array.FindIndex(fitted,
                    item => item.Id == module["id"]!.GetValue<string>());
                if (rack == 13) module["stopAtUs"] = setup.GetProperty("stopAtUs").GetInt64();
            }
        }
    }
}

internal sealed class DisruptionStopController(JsonElement setup) : IController
{
    public Decision Decide(Observation observation, string memory) => new("{}",
        observation.TimeUs != setup.GetProperty("stopAtUs").GetInt64() ? [] : [new Intent
        {
            Kind = "DeactivateAbility", EntityId = setup.GetProperty("stopShip").GetString()!,
            AbilityId = setup.GetProperty("stopModule").GetString(), CommandId = "disruption-stop",
            ObservedRevision = observation.Revision,
        }]);
}
