using System.Text.Json;
using NEngine.Core;

internal static class SmartbombCapture
{
    public static void Run(WorldState world, JsonElement setup)
    {
        var pilot = world.Ships.Single(s => s.Id == "pilot");
        var module = pilot.Abilities.Single();
        var simulation = new Simulation(world, world.Ships.ToDictionary(s => s.Team,
            s => (IController)new CycleLockController(s.Id, setup.GetProperty("commands"))));
        var observations = new List<object>();
        foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray())
        {
            simulation.RunUntil(time.GetInt64());
            observations.Add(new
            {
                world.TimeUs, pilot.Capacitor, module.Activations, module.ReadyAtUs,
                ships = world.Ships.Select(s => new { s.Id, hp = s.Defense!.Layers.Select(l => l.Hitpoints)
                    .ToArray() }).ToArray(),
            });
        }
        var parameters = pilot.Capabilities!.Abilities[module.Id];
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            parameters.CycleUs, parameters.Range, parameters.Damage, parameters.CapacitorCost,
            observations, events = simulation.Events,
        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}
