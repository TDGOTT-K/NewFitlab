using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;

// Only input adaptation and observation. The unchanged frozen runtime owns all guidance and motion.
internal static class NavigationCapture
{
    internal static string Run(WorldState world, object input, JsonElement setup)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var wire = JsonSerializer.SerializeToNode(input, options)!;
        foreach (var node in wire["ships"]!.AsArray())
        {
            var id = node!["id"]!.GetValue<string>();
            var ship = world.Ships.Single(s => s.Id == id);
            node["motionEft"] = setup.GetProperty("motionFits").GetProperty(id).GetString();
            // Uncommanded legacy ships coast. Express that same initial intent as a fitted throttle.
            node["motionThrust"] = JsonSerializer.SerializeToNode(
                ship.Velocity * (1 / ship.Capabilities!.MaxSpeed), options);
        }
        wire["navigationCommands"] = JsonNode.Parse(setup.GetProperty("navigationCommands").GetRawText());
        var controllers = world.Ships.ToDictionary(s => s.Team,
            s => (IController)new NavigationController(s.Id, setup.GetProperty("navigationCommands")));
        var simulation = new Simulation(world, controllers);
        var stats = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray().Select(t => t.GetInt64()))
        {
            simulation.RunUntil(time);
            foreach (var ship in world.Ships)
            {
                var prefix = time + "/ships/" + ship.Id + "/motion/";
                var position = ship.Position;
                var velocity = ship.Velocity;
                stats[prefix + "x"] = position.X; stats[prefix + "y"] = position.Y;
                stats[prefix + "z"] = position.Z; stats[prefix + "vx"] = velocity.X;
                stats[prefix + "vy"] = velocity.Y; stats[prefix + "vz"] = velocity.Z;
                stats[prefix + "speed"] = velocity.Length();
                stats[prefix + "range"] = (world.Ships.Single(s => s.Id != ship.Id).Position - position).Length();
            }
        }
        if (simulation.Events.Any(e => e.Kind == "CommandRejected"))
            throw new InvalidDataException("Navigation reference rejected an authored command.");
        if (simulation.Events.Count(e => e.Kind == "NavigationStarted")
            != setup.GetProperty("navigationCommands").GetArrayLength())
            throw new InvalidDataException("Navigation reference did not execute every authored command.");
        return JsonSerializer.Serialize(new { input = wire, stats, events = simulation.Events }, options);
    }
}

internal sealed class NavigationController(string ship, JsonElement commands) : IController
{
    public Decision Decide(Observation observation, string memory) => new("{}", commands.EnumerateArray()
        .Where(c => c.GetProperty("ship").GetString() == ship
            && c.GetProperty("timeUs").GetInt64() == observation.TimeUs)
        .Select(c => new Intent
        {
            Kind = "Navigate", EntityId = ship, ObservedRevision = observation.Revision,
            CommandId = ship + "/navigate/" + observation.TimeUs,
            Navigation = new(c.GetProperty("mode").GetString() == "orbit" ? "orbit" : "keep_range",
                c.GetProperty("target").GetString()!, c.GetProperty("range").GetDouble(), 1,
                c.GetProperty("mode").GetString() == "orbit" ? new(0, 0, 1) : null),
        }).ToArray());
}
