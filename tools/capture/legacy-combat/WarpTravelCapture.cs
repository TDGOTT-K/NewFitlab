using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;

// Pending source-only collector (#635), not a reference exporter or product warpTo implementation.
// Invoke only in an authorized resource window. All motion, timing, payment and command outcomes
// come from the unchanged frozen runtime. In-transit coordinates are retained native state, not
// a continuous trajectory; do not interpolate them or substitute authored SpatialTrip teleports.
internal static class WarpTravelCapture
{
    internal static string Run(WorldState world, JsonElement setup)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var controllers = world.Ships.Select(s => s.Team).Distinct().ToDictionary(team => team,
            team => (IController)new WarpAuditController(team, setup.GetProperty("commands")));
        var simulation = new Simulation(world, controllers);
        var snapshots = new List<JsonNode>();
        foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray().Select(t => t.GetInt64()))
        {
            simulation.RunUntil(time);
            // Serialize immediately: later runtime mutations must not overwrite earlier observations.
            snapshots.Add(JsonSerializer.SerializeToNode(new
            {
                timeUs = world.TimeUs,
                ships = world.Ships.Select(s => new
                {
                    s.Id, s.Team, s.Position, s.Velocity, s.CommandedVelocity, s.Motion,
                    s.SpatialPresence, s.Destroyed, s.Navigation,
                    capacitor = s.CapacitorRecharge!.At(time),
                    capabilities = s.Capabilities,
                }).ToArray(),
                requests = world.WarpRequests, trips = world.SpatialTrips,
                preparation = controllers.Keys.Order(StringComparer.Ordinal)
                    .Select(team => new { team, state = WarpEntry.Observe(world, team) }).ToArray(),
                transit = controllers.Keys.Order(StringComparer.Ordinal)
                    .Select(team => new { team, state = WarpTravel.Observe(world, team) }).ToArray(),
                // Rejections and pending/waiting outcomes are evidence, not collector failures to hide.
                outcomes = world.ScriptCommandOutcomes,
            }, options)!);
        }
        return JsonSerializer.Serialize(new
        {
            scope = "native_local_endpoint_audit_no_warpTo_mapping_or_continuous_trajectory",
            policy = world.WarpEntry, snapshots, events = simulation.Events,
        }, options);
    }
}

internal sealed class WarpAuditController(string team, JsonElement commands) : IController
{
    public Decision Decide(Observation observation, string memory)
    {
        var intents = commands.EnumerateArray().Select((command, ordinal) => (command, ordinal))
            .Where(pair => pair.command.GetProperty("timeUs").GetInt64() == observation.TimeUs
                && observation.OwnedShips.Any(s => s.Id == pair.command.GetProperty("ship").GetString()))
            .Select(pair => new Intent
            {
                Kind = pair.command.GetProperty("kind").GetString()!,
                EntityId = pair.command.GetProperty("ship").GetString()!,
                DestinationId = pair.command.TryGetProperty("destination", out var destination)
                    ? destination.GetString() : null,
                AbilityId = pair.command.TryGetProperty("ability", out var ability) ? ability.GetString() : null,
                TargetId = pair.command.TryGetProperty("target", out var target) ? target.GetString() : null,
                ObservedRevision = observation.Revision,
                CommandId = team + "/warp-audit/" + pair.ordinal,
            }).ToArray();
        return new(memory, intents);
    }
}
