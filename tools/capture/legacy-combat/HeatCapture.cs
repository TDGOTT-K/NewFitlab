using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Dogma;

// Pending #634 collector only. No heat formula, damage roll, forced burnout or product protocol here.
internal static class HeatCapture
{
    internal static string Run(WorldState world, EveBattleRequest request, JsonElement setup)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        foreach (var ship in world.Ships)
        {
            foreach (var target in setup.GetProperty("locks").GetProperty(ship.Id).EnumerateArray())
            {
                ship.Locks[target.GetString()!] = 0;
                ship.LockProgress[target.GetString()!] = 1;
                ship.CompletedLocks.Add(target.GetString()!);
            }
            // Explicitly idle initial conditions; every activation is a later native command.
            foreach (var ability in ship.Abilities) { ability.Active = false; ability.TargetId = null; }
        }
        var input = new
        {
            world.Seed,
            heatCommands = setup.GetProperty("heatCommands"),
            ships = world.Ships.Select(ship => new
            {
                ship.Id, ship.Team, ship.Position, ship.Velocity,
                heatEft = setup.GetProperty("heatFits").GetProperty(ship.Id).GetString(),
                participant = request.Participants.Single(p => p.Id == ship.Id),
                capabilities = ship.Capabilities,
                modules = ship.Abilities.Select(a => new { a.Id, a.Active, a.TargetId, a.Ammo }),
            }).ToArray(),
        };
        // Serialize initial capabilities now: native state is mutable during simulation.
        var initial = JsonSerializer.SerializeToNode(input, options)!;
        var sourceHeat = setup.TryGetProperty("sourceHeat", out var source);
        if (sourceHeat) initial["sourceHeat"] = JsonNode.Parse(source.GetRawText());
        var heatInputs = JsonSerializer.SerializeToNode(world.FittingGraphs.ToDictionary(p => p.Key,
            p => p.Value.WeaponHeat?.Heat, StringComparer.Ordinal), options);
        var controllers = world.Ships.GroupBy(s => s.Team).ToDictionary(g => g.Key,
            g => (IController)new HeatController(g.Select(s => s.Id).ToArray(),
                setup.GetProperty("heatCommands")), StringComparer.Ordinal);
        var simulation = new Simulation(world, controllers);
        var stats = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var frames = new JsonArray();
        foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray().Select(t => t.GetInt64()))
        {
            simulation.RunUntil(time);
            if (sourceHeat) SourceHeatObservations.Observe(world, time, stats, source);
            else Observe(world, time, stats);
            foreach (var e in simulation.Events.Where(e => e.Turret is not null))
            {
                var path = time.ToString(CultureInfo.InvariantCulture) + "/shots/"
                    + e.Sequence.ToString(CultureInfo.InvariantCulture) + "/";
                stats[path + "damage"] = e.Turret!.AppliedBeforeResistances;
                stats[path + "multiplier"] = e.Turret.Multiplier;
                stats[path + "hit"] = e.Turret.Hit ? 1 : 0;
            }
            var frame = JsonSerializer.SerializeToNode(new
            {
                timeUs = time,
                ships = world.Ships.Select(s => new
                {
                    s.Id,
                    rackHeat = s.RackHeat.Count == 0 ? null
                        : s.RackHeat.ToDictionary(p => p.Key, p => p.Value.At(time), StringComparer.Ordinal),
                    rackAnchors = s.RackHeat.Count == 0 ? null : s.RackHeat,
                    modules = s.Abilities.Select(a => new
                    {
                        a.Id, a.Active, a.TargetId, a.Activations, a.ReadyAtUs, a.Ammo,
                        overload = s.WeaponOverload.GetValueOrDefault(a.Id),
                        thermal = s.ModuleThermal.GetValueOrDefault(a.Id),
                        // The reference exposes durability and rack heat, not a module temperature.
                        heat = (double?)null,
                        live = s.Capabilities!.Abilities[a.Id],
                    }).ToArray(),
                }).ToArray(),
                cycles = world.WeaponHeatCycles,
            }, options)!;
            if (sourceHeat)
                foreach (var ship in world.Ships)
                {
                    var entry = frame["ships"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == ship.Id)!;
                    entry["hull"] = JsonSerializer.SerializeToNode(new { ship.Defense, ship.ShieldRecharge,
                        ship.CapacitorRecharge, ship.Capabilities }, options);
                    entry["durability"] = JsonSerializer.SerializeToNode(ship.ModuleThermal, options);
                    if (setup.TryGetProperty("lowCapacityAudit", out _))
                        entry["capacityProbe"] = JsonSerializer.SerializeToNode(
                            LowCapacityObservations.Read(world, ship), options);
                }
            frames.Add(frame);
        }
        return JsonSerializer.Serialize(new
        {
            input = initial, stats, frames, heatInputs, events = simulation.Events,
            requests = world.OverloadRequests, cycles = world.WeaponHeatCycles,
            thermalRolls = world.ThermalDamageRolls, burnouts = world.ModuleBurnouts,
            // Preserve even unsuccessful coverage in raw.json; export no answers when coverage is missing.
            coverageFailures = CoverageFailures(world, simulation, setup),
        }, options);
    }

    private static void Observe(WorldState world, long time, IDictionary<string, double> stats)
    {
        var prefix = time.ToString(CultureInfo.InvariantCulture) + "/";
        foreach (var ship in world.Ships)
        {
            var path = prefix + "ships/" + ship.Id + "/";
            stats[path + "shield"] = ship.ShieldRecharge!.At(time);
            stats[path + "armor"] = ship.Defense!.Layers[1].Hitpoints;
            stats[path + "hull"] = ship.Defense.Layers[2].Hitpoints;
            stats[path + "capacitor"] = ship.CapacitorRecharge!.At(time);
            stats[path + "destroyed"] = ship.Destroyed ? 1 : 0;
            // Missing bindings produce no numeric heat values; raw frames explicitly retain null.
            foreach (var rack in ship.RackHeat) stats[path + "heat/" + rack.Key] = rack.Value.At(time);
            foreach (var ability in ship.Abilities)
            {
                var module = prefix + "modules/" + ship.Id + "/" + ability.Id + "/";
                var live = ship.Capabilities!.Abilities[ability.Id];
                stats[module + "active"] = ability.Active ? 1 : 0;
                stats[module + "activations"] = ability.Activations;
                stats[module + "readyAtUs"] = ability.ReadyAtUs;
                stats[module + "ammo"] = ability.Ammo;
                stats[module + "live/available"] = live.Available ? 1 : 0;
                stats[module + "live/damage"] = live.Damage;
                stats[module + "live/cycleUs"] = live.CycleUs;
                stats[module + "live/capacitorCost"] = live.CapacitorCost;
                stats[module + "live/range"] = live.Range;
                if (ship.WeaponOverload.TryGetValue(ability.Id, out var overload))
                {
                    stats[module + "overload/requested"] = overload.Requested ? 1 : 0;
                    stats[module + "overload/applied"] = overload.Applied ? 1 : 0;
                }
                if (ship.ModuleThermal.TryGetValue(ability.Id, out var thermal))
                {
                    stats[module + "thermal/capacity"] = thermal.Capacity;
                    stats[module + "thermal/hitpoints"] = thermal.Hitpoints;
                    stats[module + "thermal/burned"] = ModuleThermal.IsBurned(ship, ability.Id) ? 1 : 0;
                    stats[module + "thermal/burnedAtUs"] = thermal.BurnedAtUs ?? -1;
                }
            }
        }
    }

    private static List<string> CoverageFailures(WorldState world, Simulation simulation, JsonElement setup)
    {
        var failures = new List<string>();
        if (world.Ships.Any(s => s.Destroyed)) failures.Add("Heat-only input reached ship destruction.");
        foreach (var command in setup.GetProperty("heatCommands").EnumerateArray())
        {
            var id = HeatController.CommandId(command);
            if (!simulation.Events.Any(e => e.CauseId == id && e.Kind is "CommandAccepted" or "CommandRejected"))
                failures.Add("No native command outcome: " + id);
            foreach (var e in simulation.Events.Where(e => e.CauseId == id && e.Kind == "CommandRejected"))
                if (e.Reason != "MODULE_BURNED_OUT") failures.Add("Unexpected rejection: " + id + "/" + e.Reason);
        }
        foreach (var required in setup.GetProperty("requiredBurnouts").EnumerateArray())
        {
            var ship = required.GetProperty("ship").GetString()!;
            var module = required.GetProperty("module").GetString()!;
            var burn = world.ModuleBurnouts.SingleOrDefault(b => b.ShipId == ship && b.ModuleId == module);
            if (burn is null)
            {
                failures.Add("Authored heat input did not demonstrate native burnout: " + ship + "/" + module);
                continue;
            }
            // Coverage requirements, not fabricated expected times or numeric answers.
            var later = setup.GetProperty("heatCommands").EnumerateArray().Where(c =>
                c.GetProperty("ship").GetString() == ship && c.GetProperty("module").GetString() == module
                && c.GetProperty("timeUs").GetInt64() > burn.TimeUs).ToArray();
            foreach (var command in later)
            {
                var id = HeatController.CommandId(command);
                if (!simulation.Events.Any(e => e.CauseId == id && e.Kind == "CommandRejected"
                    && e.Reason == "MODULE_BURNED_OUT"))
                    failures.Add("Missing actual post-burnout rejection: " + id);
            }
            if (!later.Any(c => c.GetProperty("kind").GetString() == "activate")
                || !later.Any(c => c.GetProperty("kind").GetString() == "overload"
                    && c.GetProperty("overheated").GetBoolean())
                || !later.Any(c => c.GetProperty("kind").GetString() == "overload"
                    && !c.GetProperty("overheated").GetBoolean()))
                failures.Add("Missing authored activation and overload on/off burnout probes.");
        }
        return failures;
    }
}

internal sealed class HeatController(string[] ships, JsonElement commands) : IController
{
    internal static string CommandId(JsonElement command) => "heat/" + command.GetProperty("ship").GetString()
        + "/" + command.GetProperty("module").GetString() + "/" + command.GetProperty("timeUs").GetInt64()
        .ToString(CultureInfo.InvariantCulture) + "/" + command.GetProperty("kind").GetString();

    public Decision Decide(Observation observation, string memory) => new(memory, commands.EnumerateArray()
        .Where(c => ships.Contains(c.GetProperty("ship").GetString())
            && c.GetProperty("timeUs").GetInt64() == observation.TimeUs)
        .Select(c => new Intent
        {
            Kind = c.GetProperty("kind").GetString() switch
            {
                "overload" => "SetModuleOverload", "activate" => "ActivateAbility",
                "deactivate" => "DeactivateAbility", _ => throw new InvalidDataException("Unknown heat command."),
            },
            EntityId = c.GetProperty("ship").GetString()!, AbilityId = c.GetProperty("module").GetString(),
            TargetId = c.TryGetProperty("target", out var target) ? target.GetString() : null,
            Overheated = c.TryGetProperty("overheated", out var hot) ? hot.GetBoolean() : null,
            ObservedRevision = observation.Revision, CommandId = CommandId(c),
        }).ToArray());
}
