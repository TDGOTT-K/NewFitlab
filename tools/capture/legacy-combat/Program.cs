using System.Text.Json;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

// Adapter links the unchanged frozen assembly; only seeds explicit initial locks and active modules.
var request = Wire.Read<EveBattleRequest>(args[1]);
var world = WorldFactory.Create(EveBattleAssembler.Create(new SdeStore(args[0]), request).Scenario);
using var seed = JsonDocument.Parse(File.ReadAllText(args[2]));
var setup = seed.RootElement;
foreach (var s in world.Ships)
{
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
        a.TargetId = a.Repair is not null ? s.Id : targets.Single();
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
                if (!turret && (a.Mechanism != "repair" || repair!.Targeting != "self"
                    || repair.AmountSampling != "activation")) throw new NotSupportedException(a.Mechanism);
                return new
                {
                    a.Id, kind = turret ? "turret" : "localRepair", a.Active,
                    target = turret ? a.TargetId : null, damage = turret ? p.Damage : 0, p.CycleUs, p.Range,
                    p.CapacitorCost,
                    profile = new { em = a.DamageProfile?.Em ?? 0, explosive = a.DamageProfile?.Explosive ?? 0,
                        kinetic = a.DamageProfile?.Kinetic ?? 0, thermal = a.DamageProfile?.Thermal ?? 0 },
                    tracking = p.Turret?.Tracking ?? 0,
                    signatureResolution = p.Turret?.SignatureResolutionMeters ?? 0,
                    falloff = p.Turret?.FalloffMeters ?? 0, a.Ammo, a.AmmoPerActivation,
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
var simulation = new Simulation(world, new Dictionary<string, IController>());
var stats = new SortedDictionary<string, double>(StringComparer.Ordinal);
string[] kinds = ["Activated", "ActivationFailed", "AmmunitionConsumed", "WeaponSampled", "TurretResolved",
    "ReloadStarted", "ReloadCompleted", "RepairScheduled", "RepairApplied", "RepairCancelled",
    "DamageRequested", "DamageAdjusted", "LayeredDamageResolved"];
foreach (var time in setup.GetProperty("observeAtUs").EnumerateArray().Select(t => t.GetInt64()))
{
    simulation.RunUntil(time);
    if (world.Ships.Any(s => s.Destroyed)) throw new NotSupportedException("Destruction outside C1 slice.");
    if (simulation.Events.Any(e => !kinds.Contains(e.Kind) && !(e.Kind == "LockCompleted" && e.TimeUs == 0)))
        throw new NotSupportedException("Event outside C1 slice.");
    var prefix = time.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
    foreach (var kind in kinds) stats[prefix + "events/" + kind] = simulation.Events.Count(e => e.Kind == kind);
    foreach (var s in world.Ships)
    {
        var path = prefix + "ships/" + s.Id + "/";
        stats[path + "shield"] = s.ShieldRecharge!.At(time);
        stats[path + "armor"] = s.Defense!.Layers[1].Hitpoints;
        stats[path + "hull"] = s.Defense.Layers[2].Hitpoints;
        stats[path + "capacitor"] = s.CapacitorRecharge!.At(time);
        foreach (var a in s.Abilities)
        {
            var module = prefix + "modules/" + s.Id + "/" + a.Id + "/";
            stats[module + "activations"] = a.Activations;
            stats[module + "readyAtUs"] = a.ReadyAtUs;
            if (a.Turret is not null) stats[module + "ammo"] = a.Ammo;
            else stats[module + "pendingDueUs"] = world.Repairs
                .Where(r => r.SourceId == s.Id && r.AbilityId == a.Id && r.Status == "pending")
                .Select(r => r.DueAtUs).DefaultIfEmpty(-1).Single();
        }
    }
}
Console.WriteLine(JsonSerializer.Serialize(new { input, stats, events = simulation.Events },
    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
