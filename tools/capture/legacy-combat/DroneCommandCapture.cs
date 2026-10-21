using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Dogma;

// Evidence collector only. Every outcome comes from the unchanged pinned runtime.
// Native commands are per member: this does not assert atomic group execution or script intent semantics.
internal static class DroneCommandCapture
{
    private static JsonSerializerOptions Options { get; } = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal static string Run(WorldState world, object input, JsonElement setup)
    {
        var groups = setup.GetProperty("droneGroups").Deserialize<DroneCaptureGroup[]>(Options)!;
        var commands = setup.GetProperty("droneCommands").Deserialize<DroneCaptureCommand[]>(Options)!;
        var times = setup.GetProperty("observeAtUs").Deserialize<long[]>()!;
<<<<<<< HEAD
        var orbit = setup.GetProperty("schemaVersion").GetInt32() == 21
            && setup.GetProperty("captureFamily").GetString() == "drone-return-orbit-v1";
        Validate(world, groups, commands, times, orbit);
=======
        var carrierLoss = setup.GetProperty("schemaVersion").GetInt32() == 21;
        Validate(world, groups, commands, times);
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
        var wire = JsonSerializer.SerializeToNode(input, Options)!;
        PrepareInput(world, wire, setup, groups);
        var controllers = groups.Select(g => world.Ships.Single(s => s.Id == g.Ship).Team).Distinct()
            .ToDictionary(team => team, team => (IController)new RuntimeDroneController(team, world, groups, commands));
        if (setup.TryGetProperty("commands", out var turretCommands))
        {
            wire["commands"] = JsonNode.Parse(turretCommands.GetRawText());
            foreach (var ship in world.Ships.Where(s => s.Drone is null && s.Abilities.Count != 0))
                controllers.Add(ship.Team, new TurretController(ship.Id, turretCommands));
        }
        var simulation = new Simulation(world, controllers);
        var stats = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var observations = new List<object>();
        foreach (var time in times)
        {
            simulation.RunUntil(time);
<<<<<<< HEAD
            Observe(world, simulation, time, groups, stats);
            if (orbit) ObserveOrbit(world, time, stats);
            observations.Add(orbit ? new
            {
                timeUs = time,
                members = world.Ships.Where(s => s.Drone is not null).Select(s => new
                {
                    s.Id, drone = ScriptDrones.Describe(s), s.DroneTask, s.Position, s.Velocity, s.Navigation,
                }).ToArray(),
            } : (object)new
=======
            Observe(world, simulation, time, groups, stats, carrierLoss);
            if (carrierLoss)
            {
                observations.Add(new { timeUs = time, ships = JsonSerializer.SerializeToNode(world.Ships, Options) });
                continue;
            }
            observations.Add(new
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
            {
                timeUs = time,
                members = world.Ships.Where(s => s.Drone is not null).Select(s => new
                {
                    s.Id, drone = ScriptDrones.Describe(s), s.DroneTask,
                    s.Position, s.Velocity,
                }).ToArray(),
            });
        }
        foreach (var command in commands)
        {
            var group = groups.Single(g => g.Ship == command.Ship && g.Path == command.Group);
            for (var i = 0; i < group.Members.Length; i++)
            {
                var id = command.Id + "/" + i;
                var outcome = simulation.Events.Single(e => e.CauseId == id
                    && e.Kind is "CommandAccepted" or "CommandRejected");
                stats["commands/" + id + "/accepted"] = outcome.Kind == "CommandAccepted" ? 1 : 0;
                stats["commands/" + id + "/rejected"] = outcome.Kind == "CommandRejected" ? 1 : 0;
                stats["commands/" + id + "/timeUs"] = outcome.TimeUs;
            }
        }
        return JsonSerializer.Serialize(new { input = wire, stats, observations, events = simulation.Events }, Options);
    }

    private static void Validate(WorldState world, DroneCaptureGroup[] groups, DroneCaptureCommand[] commands,
        long[] times, bool orbit)
    {
        if (times.Length == 0 || times[0] != 0 || times.Any(t => t < 0 || t % 1_000_000 != 0)
            || times.Zip(times.Skip(1)).Any(pair => pair.First >= pair.Second))
            throw new InvalidDataException("Drone observations require increasing whole seconds from zero.");
        var members = groups.SelectMany(g => g.Members.Select(m => g.Ship + ".drone." + m)).ToArray();
        if (groups.Length == 0 || groups.Select(g => (g.Ship, g.Path)).Distinct().Count() != groups.Length
            || members.Distinct(StringComparer.Ordinal).Count() != members.Length
            || !members.Order(StringComparer.Ordinal).SequenceEqual(world.Ships.Where(s => s.Drone is not null)
                .Select(s => s.Id).Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Groups must identify the entire native roster exactly once.");
        foreach (var group in groups)
        {
            if (group.Members.Length == 0 || !group.Path.StartsWith("drone:", StringComparison.Ordinal))
                throw new InvalidDataException("A fitted path and nonempty group are required.");
            var owner = world.Ships.Single(s => s.Id == group.Ship);
            if (owner.DroneBay is null || owner.Velocity != Vec3.Zero || owner.Abilities.Count != 0)
                throw new InvalidDataException("This evidence batch requires stationary module-free carriers.");
            foreach (var member in group.Members)
            {
                var entity = group.Ship + ".drone." + member;
                var drone = world.Ships.Single(s => s.Id == entity);
                if (drone.Drone?.Settings.OwnerId != group.Ship || drone.Drone.Status != "in_bay"
                    || world.NativeDrones[entity].Body.Combat is null)
                    throw new InvalidDataException("Conventional native combat drones must initially be in bay.");
            }
        }
        if (commands.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count() != commands.Length
            || commands.Select(c => (c.TimeUs, c.Ship, c.Group)).Distinct().Count() != commands.Length)
            throw new InvalidDataException("Unique command ids and one order per group per second are required.");
        foreach (var command in commands)
        {
            if (command.TimeUs <= 0 || command.TimeUs > times[^1] || command.TimeUs % 1_000_000 != 0
                || command.Id.Length is 0 or >100
                || !groups.Any(g => g.Ship == command.Ship && g.Path == command.Group)
                || command.Kind is not ("launch" or "engage" or "returnToBay" or "returnAndOrbit")
                || command.Kind == "returnAndOrbit" && !orbit
                || (command.Kind == "engage") != (command.Target is not null))
                throw new InvalidDataException("Invalid bounded runtime drone command.");
        }
    }

    private static void PrepareInput(WorldState world, JsonNode wire, JsonElement setup, DroneCaptureGroup[] groups)
    {
        wire["droneGroups"] = JsonNode.Parse(setup.GetProperty("droneGroups").GetRawText());
        wire["droneCommands"] = JsonNode.Parse(setup.GetProperty("droneCommands").GetRawText());
        foreach (var node in wire["ships"]!.AsArray())
        {
            var id = node!["id"]!.GetValue<string>();
            var ship = world.Ships.Single(s => s.Id == id);
            if (ship.DroneBay is not null)
                node["droneEft"] = setup.GetProperty("droneFits").GetProperty(id).GetString();
            if (ship.Drone is null) continue;
            var group = groups.Single(g => g.Members.Any(m => g.Ship + ".drone." + m == id));
            var binding = world.NativeDrones[id];
            var evaluator = new DogmaEvaluator(binding.Snapshot.Graph);
            double Read(int attribute) => evaluator.Evaluate(binding.Body.GraphItemId, attribute).Value;
            node["drone"] = JsonSerializer.SerializeToNode(new
            {
                owner = group.Ship, fitPath = group.Path, initialStatus = ship.Drone.Status,
                ship.Drone.Settings.BandwidthMegabits, maxSpeed = Read(37), cruiseSpeed = Read(508),
                mass = Read(4), inertia = Read(70), chaseDistance = Read(665), flyRange = Read(416),
                dockRange = binding.Experiment.DockRangeMeters,
                dockSpeed = binding.Experiment.DockRelativeSpeedMetersPerSecond,
            }, Options);
            // The C4 adapter's historical zeta fallback is not an initial task in this runtime-command batch.
            node["modules"]![0]!["target"] = null;
        }
    }

    private static void Observe(WorldState world, Simulation simulation, long time, DroneCaptureGroup[] groups,
        IDictionary<string, double> stats, bool carrierLoss)
    {
        var prefix = time + "/";
        foreach (var kind in new[] { "DroneStateChanged", "CommandAccepted", "CommandRejected", "ShipDestroyed",
            "LockStarted", "LockCompleted", "LockLost", "Activated", "ActivationFailed", "TurretResolved" })
            stats[prefix + "events/" + kind] = simulation.Events.Count(e => e.Kind == kind);
        foreach (var ship in world.Ships)
        {
            var path = prefix + "ships/" + ship.Id + "/";
            stats[path + "destroyed"] = ship.Destroyed ? 1 : 0;
            stats[path + "shield"] = ship.ShieldRecharge!.At(time);
            stats[path + "armor"] = ship.Defense!.Layers[1].Hitpoints;
            stats[path + "hull"] = ship.Defense.Layers[2].Hitpoints;
            if (ship.Drone is not null) ObserveMember(world, ship, path, stats);
            if (ship.DroneBay is null) continue;
            var observation = new Observation(time, world.Revision, ship.Team,
                world.Ships.Where(s => s.Team == ship.Team).ToArray(), []);
            var bay = ScriptDrones.Bay(ship, observation);
            stats[path + "bay/registeredVolume"] = bay.RegisteredVolumeCubicMeters!.Value;
            stats[path + "bay/occupiedBandwidth"] = bay.OccupiedBandwidthMegabits!.Value;
            stats[path + "bay/remainingBandwidth"] = bay.RemainingBandwidthMegabits!.Value;
            stats[path + "bay/occupiedActive"] = bay.OccupiedActive!.Value;
            stats[path + "bay/remainingActive"] = bay.RemainingActive!.Value;
        }
        foreach (var group in groups)
        {
            var path = prefix + "groups/" + group.Ship + "/" + group.Path + "/";
            var drones = group.Members.Select(m => world.Ships.Single(s => s.Id == group.Ship + ".drone." + m));
            var statuses = carrierLoss
                ? new[] { "in_bay", "deployed", "returning", "destroyed", "abandoned" }
                : new[] { "in_bay", "deployed", "returning", "destroyed" };
            foreach (var status in statuses)
                stats[path + status] = drones.Count(s => s.Drone!.Status == status);
            stats[path + "engaging"] = drones.Count(s => s.DroneTask is
                { Status: "active", Command.Kind: "EngageDrone" });
            foreach (var target in world.Ships.Where(s => s.Drone is null))
                stats[path + "target/" + target.Id] = drones.Count(s => s.DroneTask is
                    { Status: "active", Command.Kind: "EngageDrone" } task && task.Command.TargetId == target.Id);
        }
    }

    private static void ObserveMember(WorldState world, ShipState ship, string path, IDictionary<string, double> stats)
    {
        stats[path + "drone/status"] = ship.Drone!.Status switch
        {
            "in_bay" => 0, "deployed" => 1, "returning" => 2, "destroyed" => 3, "abandoned" => 4,
            _ => throw new InvalidDataException("Unexpected drone lifecycle outside this evidence slice."),
        };
        stats[path + "drone/task"] = ship.DroneTask?.Status switch { null => 0, "active" => 1, "ended" => 2,
            _ => throw new InvalidDataException("Unexpected task status.") };
        stats[path + "drone/x"] = ship.Position.X; stats[path + "drone/vx"] = ship.Velocity.X;
        var ability = ship.Abilities.Single();
        stats[path + "attack/active"] = ability.Active ? 1 : 0;
        stats[path + "attack/activations"] = ability.Activations;
        stats[path + "attack/readyAtUs"] = ability.ReadyAtUs;
        foreach (var target in world.Ships.Where(s => s.Drone is null))
        {
            stats[path + "drone/target/" + target.Id] = ship.DroneTask is
                { Status: "active", Command.Kind: "EngageDrone" } task && task.Command.TargetId == target.Id ? 1 : 0;
            stats[path + "locks/" + target.Id] = ship.CompletedLocks.Contains(target.Id) ? 1 : 0;
        }
    }

    private static void ObserveOrbit(WorldState world, long time, IDictionary<string, double> stats)
    {
        foreach (var ship in world.Ships.Where(s => s.Drone is not null))
        {
            var path = time + "/ships/" + ship.Id + "/drone/";
            stats[path + "y"] = ship.Position.Y; stats[path + "z"] = ship.Position.Z;
            stats[path + "vy"] = ship.Velocity.Y; stats[path + "vz"] = ship.Velocity.Z;
            stats[path + "returnAndOrbit"] = ship.DroneTask is
                { Status: "active", Command.Kind: "ReturnDrone" } ? 1 : 0;
        }
    }
}

internal sealed record DroneCaptureGroup(string Ship, string Path, string[] Members);
internal sealed record DroneCaptureCommand(string Id, long TimeUs, string Ship, string Group, string Kind,
    string? Target = null);

internal sealed class RuntimeDroneController(string team, WorldState world, DroneCaptureGroup[] groups,
    DroneCaptureCommand[] commands) : IController
{
    public Decision Decide(Observation observation, string memory)
    {
        var intents = new List<Intent>();
        foreach (var command in commands)
        {
            if (command.TimeUs != observation.TimeUs || world.Ships.Single(s => s.Id == command.Ship).Team != team)
                continue;
            var group = groups.Single(g => g.Ship == command.Ship && g.Path == command.Group);
            for (var i = 0; i < group.Members.Length; i++)
            {
                var member = group.Ship + ".drone." + group.Members[i];
                var engage = command.Kind == "engage";
                var task = engage || command.Kind == "returnAndOrbit";
                intents.Add(new()
                {
                    Kind = engage ? "EngageDrone" : command.Kind == "returnAndOrbit" ? "ReturnDrone"
                        : command.Kind == "launch" ? "LaunchDrone" : "RecallDrone",
                    EntityId = task ? member : group.Ship, TargetId = engage ? command.Target : task ? null : member,
                    AbilityId = engage ? "attack" : null, ObservedRevision = observation.Revision,
                    CommandId = command.Id + "/" + i,
                });
            }
        }
        return new("{}", intents);
    }
}
