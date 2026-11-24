using System.Text.Json;
using NEngine.Core;

internal static class MicroJumpCapture
{
    internal static string Run(WorldState world, JsonElement setup)
    {
        var tackle = world.Ships.Single(s => s.Id == "tackle");
        tackle.Locks["pilot"] = 0;
        tackle.LockProgress["pilot"] = 1;
        tackle.CompletedLocks.Add("pilot");
        var simulation = new Simulation(world, world.Ships.ToDictionary(s => s.Team,
            s => (IController)new CycleLockController(s.Id, setup.GetProperty("commands"))));
        var observations = new List<object>();
        foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray())
        {
            simulation.RunUntil(time.GetInt64());
            var pilot = world.Ships.Single(s => s.Id == "pilot");
            var drive = pilot.Abilities.Single();
            observations.Add(new
            {
                world.TimeUs, pilot.Position, pilot.Velocity, pilot.Capacitor,
                signature = pilot.Capabilities!.SignatureRadiusMeters!.Value,
                drive.Active, drive.Activations, drive.ReadyAtUs, drive.ShipJump,
                jumps = world.ShipJumps.ToArray(),
            });
        }
        return JsonSerializer.Serialize(new { observations, events = simulation.Events },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    }
}
