using System.Text.Json;
using NEngine.Core;

// Probe only: all commands, timers, payment and delivery execute inside the unchanged frozen assembly.
internal static class CycleLockCapture
{
    public static void Run(WorldState world, JsonElement setup)
    {
        foreach (var ship in world.Ships)
            foreach (var ability in ship.Abilities) ability.Active = false;
        var controllers = world.Ships.ToDictionary(s => s.Team,
            s => (IController)new CycleLockController(s.Id, setup.GetProperty("commands")));
        var simulation = new Simulation(world, controllers);
        var observations = new List<object>();
        foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray().Select(t => t.GetInt64()))
        {
            simulation.RunUntil(time);
            observations.Add(new
            {
                timeUs = time,
                ships = world.Ships.Select(s => new
                {
                    s.Id, limit = s.TargetCountLimits?.Maximum,
                    locks = s.CompletedLocks.Order(StringComparer.Ordinal).ToArray(),
                    pending = s.LockTimings.Where(p => !s.CompletedLocks.Contains(p.Key))
                        .OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new
                        { target = p.Key, startUs = p.Value.AnchoredAtUs,
                            completeUs = TargetLocking.Deadline(p.Value) }).ToArray(),
                    modules = s.Abilities.Select(a => new { a.Id, a.Active, a.TargetId, a.Activations,
                        a.ReadyAtUs, a.Ammo }).ToArray(),
                    armor = s.Defense!.Layers[1].Hitpoints,
                }).ToArray(),
            });
        }
        Console.WriteLine(JsonSerializer.Serialize(new { observations, events = simulation.Events },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}

internal sealed class CycleLockController(string ship, JsonElement commands) : IController
{
    public Decision Decide(Observation observation, string memory) => new("{}", commands.EnumerateArray()
        .Where(c => c.GetProperty("ship").GetString() == ship
            && c.GetProperty("timeUs").GetInt64() == observation.TimeUs)
        .Select((c, index) => new Intent
        {
            EntityId = ship, Kind = c.GetProperty("kind").GetString()!,
            AbilityId = c.TryGetProperty("module", out var module) ? module.GetString() : null,
            TargetId = c.TryGetProperty("target", out var target) ? target.GetString() : null,
            CommandId = ship + "/" + observation.TimeUs + "/" + index,
            ObservedRevision = observation.Revision,
        }).ToArray());
}
