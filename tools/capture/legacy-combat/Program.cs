using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Host;

// Adapter links the unchanged frozen assembly; seeds initial state and submits explicit scenario intents.
var request = Wire.Read<EveBattleRequest>(args[1]);
var store = new SdeStore(args[0]);
WorldState world;
try { world = WorldFactory.Create(EveBattleAssembler.Create(store, request).Scenario); }
catch (EngineException error)
{
    Console.Error.WriteLine(JsonSerializer.Serialize(new { error.Code, error.Details, error.Issues }));
    throw;
}
using var seed = JsonDocument.Parse(File.ReadAllText(args[2]));
var setup = seed.RootElement;
if (setup.TryGetProperty("cycleLockProbe", out _)) { CycleLockCapture.Run(world, setup); return; }
if (setup.TryGetProperty("smartbombProbe", out _)) { SmartbombCapture.Run(world, setup); return; }
if (setup.TryGetProperty("microJumpProbe", out _))
{
    Console.WriteLine(MicroJumpCapture.Run(world, setup));
    return;
}
var version = setup.TryGetProperty("schemaVersion", out var schema) ? schema.GetInt32() : 1;
var orbit = setup.TryGetProperty("captureFamily", out var family) && family.GetString() == "drone-return-orbit-v1";
var carrierLoss = version == 21 && !orbit && setup.TryGetProperty("droneGroups", out _)
    && setup.TryGetProperty("commands", out _) && setup.TryGetProperty("inactiveAbilities", out _);
var sourceHeat = setup.TryGetProperty("sourceHeat", out _);
if (version == 21 && (Convert.ToInt32(orbit) + Convert.ToInt32(carrierLoss) + Convert.ToInt32(sourceHeat)) != 1)
    throw new InvalidDataException("Unknown schema21 capture family.");
if (setup.TryGetProperty("warpTravelAudit", out var audit) && audit.GetBoolean())
{
    Console.WriteLine(WarpTravelCapture.Run(world, setup));
    return;
}
if (version == 20 || version == 21 && sourceHeat)
{
    Console.WriteLine(HeatCapture.Run(world, request, setup));
    return;
}
foreach (var s in world.Ships)
{
    if (s.Drone is not null) continue;
    var targets = setup.GetProperty("locks").GetProperty(s.Id).EnumerateArray()
        .Select(x => x.GetString()!).ToArray();
    foreach (var target in targets)
    {
        s.Locks[target] = 0;
        s.LockProgress[target] = 1;
        s.CompletedLocks.Add(target);
    }
    foreach (var a in s.Abilities)
    {
        a.Active = true;
        if ((version is 11 or 12 || carrierLoss)
            && setup.GetProperty("inactiveAbilities").TryGetProperty(s.Id, out var inactive))
            a.Active = !inactive.EnumerateArray().Any(i => i.GetString() == a.Id);
        a.TargetId = version == 16 ? setup.GetProperty("energyTargets").GetProperty(s.Id).GetString()
            : version == 15 ? setup.GetProperty("repairTargets").GetProperty(s.Id)
            [s.Abilities.IndexOf(a)].GetString() : a.Repair is not null || version == 8 ? s.Id
            : version == 5 ? targets[0] : targets.Single();
    }
}
object V(Vec3 v) => new { v.X, v.Y, v.Z };
object D(DamageVector v) => new { v.Em, v.Explosive, v.Kinetic, v.Thermal };
var input = new
{
    world.Seed,
    ships = world.Ships.Select(s =>
    {
        var caps = s.Capabilities!;
        object Layer(int i, string name) => new
        {
            s.Defense!.Layers[i].Capacity, s.Defense.Layers[i].Hitpoints,
            resonances = D(caps.DefenseResonances[name]),
        };
        return new
        {
            s.Id, s.Team, position = V(s.Position), velocity = V(s.Velocity),
            signatureRadius = caps.SignatureRadiusMeters!.Value, caps.LockRange, caps.DamageTakenMultiplier,
            capacitorCapacity = s.CapacitorRecharge!.Capacity,
            capacitorRechargeSeconds = s.CapacitorRecharge.RechargeSeconds, s.Capacitor,
            shieldRechargeSeconds = s.ShieldRecharge!.RechargeSeconds,
            shield = Layer(0, "shield"), armor = Layer(1, "armor"), hull = Layer(2, "hull"),
            lockedTargets = s.CompletedLocks.ToArray(),
            modules = s.Abilities.Select(a =>
            {
                var p = caps.Abilities[a.Id];
                var turret = a.Turret is not null && a.Mechanism == "direct";
                var repair = a.Repair;
                var remote = version == 15 && repair?.Targeting == "remote";
                var neutralizer = version == 6 && p.Energy?.Operation == "neutralize";
                var nos = version == 7 && p.Energy?.Operation == "nosferatu";
                var injection = version == 8 && p.Energy?.Operation == "inject";
                var remoteCapacitor = version == 16 && p.Energy?.Operation == "transmit";
                var ecm = version == 9 && a.Effects.Any(e => e.Ecm is not null);
                var damp = version == 10 && a.Effects.Any(e => e.SensorDampening);
                var disruption = version == 11 && a.Effects.Any(e => e.Channel == EffectChannel.TurretTracking);
                var web = version == 13 && a.Effects.Any(e => e.Channel == EffectChannel.MaxSpeed);
                var painter = version == 14 && a.Effects.Any(e => e.Channel == EffectChannel.SignatureRadius);
                var warp = version == 12 && a.Effects.Any(e => e.Channel == EffectChannel.WarpScrambleStatus);
                if (!turret && !neutralizer && !nos && !injection && !ecm && !damp && !disruption
                    && !warp && !web && !painter && !remote && !remoteCapacitor
                    && (a.Mechanism != "repair" || repair!.Targeting != "self"
                    || repair.AmountSampling != "activation")) throw new NotSupportedException(a.Mechanism);
                return new
                {
                    a.Id, kind = remoteCapacitor ? "remoteCapacitor"
                        : remote ? "remoteRepair" : painter ? "targetPainter" : web ? "stasisWeb"
                        : warp ? "warpDisruption"
                        : disruption ? "trackingDisruption"
                        : damp ? "sensorDamp" : ecm ? "ecm"
                        : injection ? "injection" : nos ? "nos"
                        : neutralizer ? "neutralizer" : turret ? "turret" : "localRepair",
                    a.Active,
                    target = remote || turret || neutralizer || nos || ecm || damp || disruption
                        || warp || web || painter || remoteCapacitor
                        ? a.TargetId ?? (s.Drone is not null ? "zeta" : null) : null,
                    damage = turret ? p.Damage : 0, p.CycleUs, p.Range,
                    p.CapacitorCost,
                    profile = new { em = a.DamageProfile?.Em ?? 0, explosive = a.DamageProfile?.Explosive ?? 0,
                        kinetic = a.DamageProfile?.Kinetic ?? 0, thermal = a.DamageProfile?.Thermal ?? 0 },
                    tracking = p.Turret?.Tracking ?? 0,
                    signatureResolution = p.Turret?.SignatureResolutionMeters ?? 0,
                    falloff = remote ? repair!.FalloffMeters ?? 0 : p.Turret?.FalloffMeters ?? 0,
                    a.Ammo, a.AmmoPerActivation,
                    reloadCapacity = a.ReloadSettings?.Capacity ?? 0,
                    reloadDurationUs = a.ReloadSettings?.DurationUs ?? 0,
                    automaticReload = a.ReloadSettings?.Automatic ?? false, reloadReserve = a.Reload.Reserve,
                    repairLayer = repair?.Layer ?? "armor", repairAmount = p.RepairAmount ?? 0,
                    repairAtEnd = repair?.Timing == "end",
                };
            }).ToArray(),
        };
    }).ToArray(),
};
var controllers = new Dictionary<string, IController>();
if (version == 19 || version == 21 && (orbit || carrierLoss))
{
    Console.WriteLine(DroneCommandCapture.Run(world, input, setup));
    return;
}
if (version == 18)
{
    Console.WriteLine(NavigationCapture.Run(world, input, setup));
    return;
}
if (version == 17) controllers.Add("alpha", new ReloadController(setup.GetProperty("reloadCommands")));
if (version is 11 or 12)
    controllers.Add(setup.GetProperty("stopShip").GetString()!, new DisruptionStopController(setup));
if (version is 13 or 14)
    controllers.Add(setup.GetProperty("stopShip").GetString()!, new DisruptionStopController(setup));
if (version == 10)
    controllers.Add("alpha", new DampController(setup.GetProperty("stopAtUs").GetInt64()));
if (version == 4)
    controllers.Add("alpha", new DroneController(world.Ships.Single(s => s.Drone is not null).Id,
        setup.GetProperty("recallAtUs").GetInt64()));
if (version == 5)
    foreach (var ship in world.Ships)
        controllers.Add(ship.Team, new TurretController(ship.Id, setup.GetProperty("commands")));
var simulation = new Simulation(world, controllers);
var stats = new SortedDictionary<string, double>(StringComparer.Ordinal);
var kinds = CombatEventObservations.Kinds(version);
foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray().Select(t => t.GetInt64()))
{
    simulation.RunUntil(time);
    if (version != 5 && world.Ships.Any(s => s.Destroyed))
        throw new NotSupportedException("Destruction outside C1 slice.");
    if (version is not (4 or 5) && simulation.Events.Any(e => !kinds.Contains(e.Kind)
        && !(e.Kind == "LockCompleted" && e.TimeUs == 0)))
        throw new NotSupportedException("Event outside combat slice: " + string.Join(", ",
            simulation.Events.Where(e => !kinds.Contains(e.Kind)
                && !(e.Kind == "LockCompleted" && e.TimeUs == 0)).Select(e => e.Kind).Distinct()));
    var prefix = time.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
    var counts = simulation.Events.GroupBy(e => e.Kind)
        .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
    CombatEventObservations.Project(kinds, prefix, counts, stats);
    if (version == 2)
    {
        var ordinals = new Dictionary<(string, string), int>();
        foreach (var e in simulation.Events.Where(e => e.Kind == "TurretResolved"))
        {
            var key = (e.SourceId!, e.EntityId!);
            var ordinal = ordinals.GetValueOrDefault(key) + 1;
            ordinals[key] = ordinal;
            var path = e.TimeUs.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "/shots/" + e.SourceId + "/" + e.EntityId + "/" + ordinal + "/";
            var shot = e.Turret!;
            stats[path + "chance"] = shot.Chance.HitChance;
            stats[path + "sample"] = shot.Sample;
            stats[path + "hit"] = shot.Hit ? 1 : 0;
            stats[path + "wrecking"] = shot.Wrecking ? 1 : 0;
            stats[path + "multiplier"] = shot.Multiplier;
            stats[path + "damage"] = shot.AppliedBeforeResistances;
        }
    }
    foreach (var s in world.Ships)
    {
        var path = prefix + "ships/" + s.Id + "/";
        stats[path + "shield"] = s.ShieldRecharge!.At(time);
        stats[path + "armor"] = s.Defense!.Layers[1].Hitpoints;
        stats[path + "hull"] = s.Defense.Layers[2].Hitpoints;
        stats[path + "capacitor"] = s.CapacitorRecharge!.At(time);
        if (version == 16) RemoteCapacitorCapture.Ship(world, s, path, stats);
        if (version == 11) DisruptionCapture.Ship(s, path, stats);
        if (version == 13) WebCapture.Ship(s, path, stats);
        if (version == 14) PainterCapture.Ship(s, path, stats);
        if (version == 12) stats[path + "warp/status"] = s.Capabilities!.WarpStatus!.Value;
        if (version is 5 or 9 or 10)
        {
            stats[path + "destroyed"] = s.Destroyed ? 1 : 0;
            foreach (var target in world.Ships)
                stats[path + "locks/" + target.Id] = s.CompletedLocks.Contains(target.Id) ? 1 : 0;
            if (version == 9)
            {
                stats[path + "ecm/sources"] = s.Capabilities!.EcmSources.Count;
                var other = world.Ships.Single(t => t.Id != s.Id);
                stats[path + "ecm/sourceLockAllowed"] = EffectSystem.LockFailure(world, s, other) is null ? 1 : 0;
            }
        }
        if (version == 10) DampCapture.Ship(world, s, path, stats);
        if (version == 4 && s.Drone is not null)
        {
            stats[path + "drone/status"] = s.Drone.Status switch
            { "in_bay" => 0, "deployed" => 1, "returning" => 2, _ => throw new NotSupportedException() };
            stats[path + "drone/x"] = s.Position.X;
            stats[path + "drone/vx"] = s.Velocity.X;
        }
        foreach (var a in s.Abilities)
        {
            var module = prefix + "modules/" + s.Id + "/" + a.Id + "/";
            stats[module + "activations"] = a.Activations;
            stats[module + "readyAtUs"] = a.ReadyAtUs;
            if (version == 17) ReloadCapture.Observe(world, simulation, s, a, module, stats);
            if (version == 15) RepairCapture.Observe(s, a, module, stats);
            if (version == 5)
            {
                stats[module + "active"] = a.Active ? 1 : 0;
                // Stopped abilities may retain their historical target string in legacy.
                // Only a live active reference is part of the C5 observation contract.
                foreach (var target in world.Ships)
                    stats[module + "target/" + target.Id] = a.Active && a.TargetId == target.Id ? 1 : 0;
            }
            if (version == 16) RemoteCapacitorCapture.Observe(world, simulation, s, a, module, stats);
            else if (version == 12) WarpCapture.Observe(world, s, a, module, stats);
            else if (version == 11) DisruptionCapture.Observe(world, s, a, module, stats);
            else if (version == 13) WebCapture.Observe(world, s, a, module, stats);
            else if (version == 14) PainterCapture.Observe(world, s, a, module, stats);
            else if (version == 10) DampCapture.Observe(world, s, a, module, stats);
            else if (version == 9) EcmCapture.Observe(world, s, a, module, stats);
            else if (version is 6 or 7 or 8)
            {
                stats[module + "active"] = a.Active ? 1 : 0;
                stats[module + "retryAtUs"] = a.Retry?.RetryAtUs ?? -1;
                var e = simulation.Events.LastOrDefault(e => e.Kind == "EnergyResolved"
                    && e.SourceId == s.Id && e.EntityId == a.Id);
                var energy = e?.Energy;
                stats[module + "energy/timeUs"] = e?.TimeUs ?? -1;
                stats[module + "energy/requested"] = energy?.Requested ?? 0;
                stats[module + "energy/applied"] = energy?.Applied ?? 0;
                stats[module + "energy/sourceBefore"] = energy?.SourceBefore ?? 0;
                stats[module + "energy/sourceAfter"] = energy?.SourceAfter ?? 0;
                stats[module + "energy/targetBefore"] = energy?.TargetBefore ?? 0;
                stats[module + "energy/targetAfter"] = energy?.TargetAfter ?? 0;
                if (version != 8)
                    stats[module + "energy/rangeMultiplier"] = energy?.Inputs!.Range!.Multiplier ?? 0;
                if (version == 8)
                {
                    stats[module + "ammo"] = a.Ammo;
                    stats[module + "reserve"] = a.Reload.Reserve;
                    stats[module + "consumed"] = simulation.Events.Count(e => e.Kind == "AmmunitionConsumed"
                        && e.SourceId == s.Id && e.EntityId == a.Id);
                }
                if (version == 7)
                    stats[module + "energy/conditionSatisfied"] = energy is null ? 0
                        : energy.Reason == "NOS_AMOUNT_CONDITION" ? 0 : 1;
            }
            else if (a.Turret is not null) stats[module + "ammo"] = a.Ammo;
            else stats[module + "pendingDueUs"] = world.Repairs
                .Where(r => r.SourceId == s.Id && r.AbilityId == a.Id && r.Status == "pending")
                .Select(r => r.DueAtUs).DefaultIfEmpty(-1).Single();
        }
    }
}
var output = JsonSerializer.SerializeToNode(new { input, stats, events = simulation.Events },
    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
if (version == 9) EcmCapture.Fits(output, setup, request, store);
if (version == 17) ReloadCapture.Fits(output, setup);
if (version == 16) RemoteCapacitorCapture.Fits(output, setup, request, store);
if (version == 10) DampCapture.Fits(output, setup, request, store);
if (version == 11) DisruptionCapture.Fits(output, setup, request, store);
if (version == 13) WebCapture.Fits(output, setup, request, store);
if (version == 14) PainterCapture.Fits(output, setup, request, store);
if (version == 15) RepairCapture.Fits(output, setup, request, store);
if (version == 12) WarpCapture.Fits(output, setup, request, store);
if (version == 5) output["input"]!["commands"] = JsonNode.Parse(setup.GetProperty("commands").GetRawText());
if (version is 6 or 7 or 8)
    foreach (var ship in output["input"]!["ships"]!.AsArray())
    {
        ship![version == 8 ? "injectionEft" : version == 6 ? "neutralizerEft" : "nosEft"]
            = setup.GetProperty(version == 8 ? "injectionFits" : version == 6 ? "neutralizerFits" : "nosFits")
            .GetProperty(ship["id"]!.GetValue<string>()).GetString();
        var items = request.Participants.Single(p => p.Id == ship["id"]!.GetValue<string>()).Fit.Items
            .Where(item => store.Read("typeDogma", item.TypeId).GetProperty("dogmaEffects").EnumerateArray()
                .Any(e => e.GetProperty("effectID").GetInt32() == (version == 8 ? 13 : 12)));
        foreach (var module in ship["modules"]!.AsArray())
        {
            var ordinal = items.Select((item, index) => (item, index))
                .Single(pair => pair.item.Id == module!["id"]!.GetValue<string>()).index;
            module!["fitPath"] = (version == 8 ? "med:" : "high:") + ordinal;
        }
    }
if (version == 2)
    foreach (var ship in output["input"]!["ships"]!.AsArray())
        if (setup.GetProperty("motionFits").TryGetProperty(ship!["id"]!.GetValue<string>(), out var eft))
            ship["motionEft"] = eft.GetString();
if (version == 4)
    foreach (var ship in output["input"]!["ships"]!.AsArray())
    {
        var s = world.Ships.Single(s => s.Id == ship!["id"]!.GetValue<string>());
        if (s.DroneBay is not null)
            ship!["droneEft"] = setup.GetProperty("droneFits").GetProperty(s.Id).GetString();
        if (s.Drone is not null)
        {
            var body = world.NativeDrones[s.Id].Body;
            var binding = world.NativeDrones[s.Id];
            var evaluator = new DogmaEvaluator(binding.Snapshot.Graph);
            double Read(int attribute) => evaluator.Evaluate(body.GraphItemId, attribute).Value;
            ship!["drone"] = JsonSerializer.SerializeToNode(new
            {
                owner = s.Drone.Settings.OwnerId, target = "zeta",
                recallAtUs = setup.GetProperty("recallAtUs").GetInt64(),
                s.Drone.Settings.BandwidthMegabits, maxSpeed = Read(37), cruiseSpeed = Read(508),
                mass = Read(4), inertia = Read(70), chaseDistance = Read(665), flyRange = Read(416),
                dockRange = binding.Experiment.DockRangeMeters,
                dockSpeed = binding.Experiment.DockRelativeSpeedMetersPerSecond,
            }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        }
    }
Console.WriteLine(output.ToJsonString());

sealed class DroneController(string drone, long recallAtUs) : IController
{
    public Decision Decide(Observation observation, string memory)
    {
        Intent Command(string kind, string entity, string target, string id, string? ability = null) => new()
        {
            Kind = kind, EntityId = entity, TargetId = target, CommandId = id,
            ObservedRevision = observation.Revision, AbilityId = ability,
        };
        if (observation.TimeUs == 0)
            return new("{}", [Command("LaunchDrone", "alpha", drone, "launch"),
                Command("EngageDrone", drone, "zeta", "engage", "attack")]);
        if (observation.TimeUs == recallAtUs)
            return new("{}", [Command("RecallDrone", "alpha", drone, "recall")]);
        return new("{}", []);
    }
}

// Scenario inputs only: existing frozen APIs execute the intents and produce all responses and cleanup.
sealed class TurretController(string ship, JsonElement commands) : IController
{
    public Decision Decide(Observation observation, string memory) => new("{}", commands.EnumerateArray()
        .Where(c => c.GetProperty("ship").GetString() == ship
            && c.GetProperty("timeUs").GetInt64() == observation.TimeUs)
        .Select(c => new Intent
        {
            Kind = "ActivateAbility", EntityId = ship, AbilityId = c.GetProperty("module").GetString(),
            TargetId = c.GetProperty("target").GetString(), ObservedRevision = observation.Revision,
            CommandId = ship + "/" + c.GetProperty("module").GetString() + "/" + observation.TimeUs,
        }).ToArray());
}
