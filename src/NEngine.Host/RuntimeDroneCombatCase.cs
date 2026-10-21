using System.Globalization;
using NEngine.Data;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host;

/// <summary>Projects schema19/21 actual collector observations, without generating reference answers.</summary>
public static class RuntimeDroneCombatCase
{
    public static bool Valid(CombatCase scenario) => scenario.Input.DroneCommands is { Length: > 0 }
        && scenario.Input.DroneGroups is { Length: > 0 }
        && scenario.Input.Ships.Any(s => s.Drone is not null)
        && scenario.Input.Ships.All(s => s.MotionEft is null && s.Velocity == Vec3.Zero
<<<<<<< HEAD
            && (s.Drone is null ? s.Modules.Length == 0 || scenario.CaptureFamily == "drone-return-orbit-v1"
                && s.DroneEft is null && s.Modules.All(m => m.Kind == ModuleKind.Turret)
=======
            && (s.Drone is null ? s.Modules.Length == 0 || scenario.SchemaVersion == 21
                && s.Modules.All(m => m.Kind == ModuleKind.Turret && !m.Active)
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
                : s.Drone.InitialStatus == "in_bay"))
        && scenario.ObserveAtUs.All(t => t >= 0 && t % 1_000_000 == 0)
        && scenario.Input.DroneCommands.All(c => c.TimeUs <= scenario.ObserveAtUs[^1]
            && (c.Kind != "returnAndOrbit" || scenario.CaptureFamily == "drone-return-orbit-v1"));

    public static IReadOnlyDictionary<string, double> Run(CombatCase scenario, StaticData data)
    {
        var admitted = CombatAdmission.Compile(scenario.Input.Scenario(data));
        var session = admitted.Value ?? throw new InvalidDataException(admitted.Error + ": " + admitted.Location);
        var definition = session.Definition;
        var simulation = new Simulation(session.Simulation);
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var drones = simulation.Api<DroneApi>(EveModules.Id(EveModule.Drones));
        var space = simulation.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var outcomes = new List<DomainEvent>();
        foreach (var time in scenario.ObserveAtUs)
        {
            simulation.AdvanceTo(time);
            foreach (var e in simulation.DrainEvents())
            {
                var kind = e.Code == (int)ProjectionFact.LockStarted ? "LockStarted"
                    : e.Code == (int)ProjectionFact.LockCompleted ? "LockCompleted" : ((EveEvent)e.Code).ToString();
                counts[kind] = counts.GetValueOrDefault(kind) + 1;
                if (e.Code is (int)EveEvent.CommandAccepted or (int)EveEvent.CommandRejected) outcomes.Add(e);
            }
            var prefix = time.ToString(CultureInfo.InvariantCulture) + "/";
            foreach (var kind in new[] { "DroneStateChanged", "CommandAccepted", "CommandRejected", "ShipDestroyed",
                "LockStarted", "LockCompleted", "LockLost", "Activated", "ActivationFailed", "TurretResolved" })
                result[prefix + "events/" + kind] = counts.GetValueOrDefault(kind);
            for (var s = 0; s < definition.Ships.Length; s++)
            {
                var ship = definition.Ship(s);
                var path = prefix + "ships/" + definition.Ships[s].Id + "/";
                Hitpoints(ship, path, time);
                var roster = Enumerable.Range(0, definition.Drones.Length)
                    .Where(d => definition.Drones[d].Owner == s).ToArray();
                if (roster.Length == 0) continue;
<<<<<<< HEAD
                var occupied = roster.Where(d => drones.Read(definition.Drone(d)).Status
                    is DroneStatus.Deployed or DroneStatus.Returning).ToArray();
=======
                var occupied = roster.Where(d => drones.OccupiesResources(definition.Drone(d))).ToArray();
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
                var bandwidth = occupied.Sum(d => definition.Drones[d].Parameters.Bandwidth);
                var limits = definition.Drones[roster[0]].Parameters;
                result[path + "bay/registeredVolume"] = roster.Sum(d => definition.Drones[d].Parameters.Volume);
                result[path + "bay/occupiedBandwidth"] = bandwidth;
                result[path + "bay/remainingBandwidth"] = limits.BandwidthLimit - bandwidth;
                result[path + "bay/occupiedActive"] = occupied.Length;
                result[path + "bay/remainingActive"] = limits.ActiveLimit - occupied.Length;
            }
            for (var d = 0; d < definition.Drones.Length; d++)
            {
                var entity = definition.Drone(d);
                var path = prefix + "ships/" + definition.Drones[d].Id + "/";
                var row = drones.Read(entity);
                Hitpoints(entity, path, time);
                result[path + "drone/status"] = (int)row.Status;
                result[path + "drone/task"] = row.Task == 3 ? 1 : row.Task;
                result[path + "drone/x"] = space.Read(entity).Position.X;
                result[path + "drone/vx"] = space.Read(entity).Velocity.X;
                if (scenario.CaptureFamily == "drone-return-orbit-v1")
                {
                    var body = space.Read(entity);
                    result[path + "drone/y"] = body.Position.Y; result[path + "drone/z"] = body.Position.Z;
                    result[path + "drone/vy"] = body.Velocity.Y; result[path + "drone/vz"] = body.Velocity.Z;
                    result[path + "drone/returnAndOrbit"] = row.Task == 3 ? 1 : 0;
                }
                result[path + "attack/active"] = row.Active ? 1 : 0;
                result[path + "attack/activations"] = row.Activations;
                result[path + "attack/readyAtUs"] = row.ReadyAtUs;
                for (var t = 0; t < definition.Ships.Length; t++)
                {
                    result[path + "drone/target/" + definition.Ships[t].Id] =
                        row.Task == 1 && row.Target == t ? 1 : 0;
                    result[path + "locks/" + definition.Ships[t].Id] = row.LockTarget == t ? 1 : 0;
                }
            }
            foreach (var group in scenario.Input.DroneGroups!)
            {
                var path = prefix + "groups/" + group.Ship + "/" + group.Path + "/";
                var members = group.Members.Select(m => Member(group, m)).Select(d => drones.Read(definition.Drone(d)))
                    .ToArray();
                result[path + "in_bay"] = members.Count(r => r.Status == DroneStatus.InBay);
                result[path + "deployed"] = members.Count(r => r.Status == DroneStatus.Deployed);
                result[path + "returning"] = members.Count(r => r.Status == DroneStatus.Returning);
                result[path + "destroyed"] = members.Count(r => r.Status == DroneStatus.Destroyed);
                if (scenario.SchemaVersion == 21)
                    result[path + "abandoned"] = members.Count(r => r.Status == DroneStatus.Abandoned);
                result[path + "engaging"] = members.Count(r => r.Task == 1);
                for (var t = 0; t < definition.Ships.Length; t++)
                    result[path + "target/" + definition.Ships[t].Id] =
                        members.Count(r => r.Task == 1 && r.Target == t);
            }
        }
        foreach (var command in scenario.Input.DroneCommands!)
        {
            var group = scenario.Input.DroneGroups!.Single(g => g.Ship == command.Ship && g.Path == command.Group);
            for (var i = 0; i < group.Members.Length; i++)
            {
                var member = Member(group, group.Members[i]);
                var module = definition.Module(definition.Drones[member].Weapon);
                var outcome = outcomes.Single(e => e.TimeUs == command.TimeUs && e.Subject == module);
                var path = "commands/" + command.Id + "/" + i + "/";
                result[path + "accepted"] = outcome.Code == (int)EveEvent.CommandAccepted ? 1 : 0;
                result[path + "rejected"] = outcome.Code == (int)EveEvent.CommandRejected ? 1 : 0;
                result[path + "timeUs"] = outcome.TimeUs;
            }
        }
        return result;

        int Member(CombatDroneGroup group, string member) => Enumerable.Range(0, definition.Drones.Length)
            .Single(d => definition.Drones[d].Id == group.Ship + ".drone." + member);
        void Hitpoints(EntityId entity, string path, long time)
        {
            var hp = defense.Hitpoints(entity, time);
            result[path + "shield"] = hp.Shield; result[path + "armor"] = hp.Armor; result[path + "hull"] = hp.Hull;
            result[path + "destroyed"] = hp.Hull == 0 ? 1 : 0;
        }
    }
}
