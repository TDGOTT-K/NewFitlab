using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private sealed record Projectile(EntityInfo Info, Vec3 Position, Vec3 Velocity, Vec3 Heading);
    private readonly SortedDictionary<int, Projectile> projectiles = [];
    private readonly Dictionary<long, string> launches = [], launchIds = [];
    private readonly Dictionary<int, EntityInfo> droneInfos = [];
    private readonly HashSet<int> liveDrones = [];

    private void SpawnProjectile(DomainEvent e, Dictionary<(long Sequence, int Role), double[]> positions,
        List<ReplayEvent> output)
    {
        var module = runtime.Definition.ModuleOf(new((int)e.Value, 0));
        var source = runtime.Definition.Ships[module.Ship].Id;
        var fit = setup.Fits[source];
        var item = fit.Items.FirstOrDefault(i => i.Path == ModulePath(module));
        var type = item is { Other: >= 0 } ? fit.Items[item.Other].TypeId : module.ReloadChargeTypeId;
        var group = fit.Data.Type(type).GroupId;
        double? radius = fit.Data.TryGetTypeAttribute(fit.Data.Type(type), 162, out var value) ? value : null;
        var info = new EntityInfo(launchIds[e.CauseSequence], "missile", runtime.Definition.Ships[module.Ship].Team,
            source, source + "/" + ModulePath(module), type, group, "Missile", radius,
            Frozen(new Dictionary<string, double?> { ["maxSpeed"] = module.Missile!.MaxVelocity }), []);
        var position = Point(positions[(e.Sequence, 1)]);
        var velocity = Point(positions[(e.Sequence, 4)]);
        var heading = Point(positions[(e.Sequence, 5)]);
        projectiles.Add(e.Subject.Index, new(info, position, velocity, heading));
        infos.Add(info.Id, info);
        output.Add(Event(e.TimeUs, "spawned", source, Name(e.Target), ModulePath(module),
            new() { ["entity"] = info, ["pos"] = Vector(position), ["vel"] = Vector(velocity),
                ["heading"] = Vector(heading) }));
    }

    private void RemoveProjectile(DomainEvent e, Dictionary<(long Sequence, int Role), double[]> positions,
        List<ReplayEvent> output)
    {
        var child = projectiles[e.Subject.Index];
        var position = Point(positions[(e.CauseSequence, 2)]);
        output.Add(Event(e.TimeUs, "despawned", child.Info.OwnerId, Name(e.Target), child.Info.ParentId,
            new() { ["entityId"] = child.Info.Id, ["reason"] = e.Value == 1 ? "impact" : "expired",
                ["pos"] = Vector(position) }));
        projectiles.Remove(e.Subject.Index);
    }

    private void DroneEvent(DomainEvent e, Dictionary<(long Sequence, int Role), double[]> positions,
        List<ReplayEvent> output)
    {
        var ordinal = runtime.Definition.DroneOrdinal(e.Target);
        var drone = runtime.Definition.Drones[ordinal];
        var owner = runtime.Definition.Ships[drone.Owner];
<<<<<<< HEAD
        if ((DroneStatus)e.Value is DroneStatus.Returning or DroneStatus.Abandoned) return;
=======
        if ((DroneStatus)e.Value == DroneStatus.Returning) return;
        if ((DroneStatus)e.Value == DroneStatus.Abandoned)
        {
            output.Add(Event(e.TimeUs, "droneState", owner.Id, droneInfos[ordinal].Id, null,
                new() { ["status"] = "abandoned", ["reason"] = EveReasonText.Of((EveReason)e.Reason) }));
            return;
        }
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
        if ((DroneStatus)e.Value is DroneStatus.InBay or DroneStatus.Destroyed)
        {
            if (!liveDrones.Remove(ordinal)) return;
            output.Add(Event(e.TimeUs, "despawned", owner.Id, null, null,
                new() { ["entityId"] = droneInfos[ordinal].Id,
                    ["reason"] = (DroneStatus)e.Value == DroneStatus.Destroyed
                        || e.Reason == (int)EveReason.TargetDestroyed ? "destroyed" : "recalled",
                    ["pos"] = Array.AsReadOnly(positions[(e.Sequence, 2)]) }));
            return;
        }
        var info = DroneInfo(ordinal);
        liveDrones.Add(ordinal);
        output.Add(Event(e.TimeUs, "spawned", owner.Id, null, null,
            new() { ["entity"] = info, ["pos"] = Array.AsReadOnly(positions[(e.Sequence, 2)]),
                ["vel"] = Vector(Vec3.Zero), ["heading"] = Heading(Vec3.Zero) }));
    }

    private EntityInfo DroneInfo(int ordinal)
    {
        if (droneInfos.TryGetValue(ordinal, out var existing)) return existing;
        var drone = runtime.Definition.Drones[ordinal];
        var owner = runtime.Definition.Ships[drone.Owner];
        var fit = setup.Fits[owner.Id];
        var item = fit.Items.First(i => i.Path == drone.Parameters.FitPath);
        var values = fit.Evaluate().Items[item.Path!];
        var id = Allocate("drone");
        var info = new EntityInfo(id, "drone", owner.Team, owner.Id, owner.Id + "/" + item.Path,
            item.TypeId, item.GroupId, drone.Id, values.GetValueOrDefault(162),
            Frozen(BaseAttributes.ToDictionary(a => a.Name,
                a => values.TryGetValue(a.Attribute, out var v) ? (double?)v : null)), []);
        droneInfos[ordinal] = info;
        infos.Add(info.Id, info);
        return info;
    }

    private void ProjectChildren(List<ReplayEntity> entities)
    {
        foreach (var p in projectiles.Values)
            entities.Add(new(p.Info.Id, Vector(p.Position), Vector(p.Velocity), Vector(p.Heading), null, null,
                "alive", null, [], [], new(null, null, null), Frozen(new Dictionary<string, double?>())));
        foreach (var d in liveDrones.Order())
        {
            var e = runtime.Definition.Drone(d);
            var body = space.Read(e);
            var hp = defense.Hitpoints(e, runtime.World.TimeUs);
            entities.Add(new(droneInfos[d].Id, Vector(body.Position), Vector(body.Velocity), Heading(body.Velocity),
                Array.AsReadOnly(new[] { hp.Shield, hp.Armor, hp.Hull }), capacitor.Amount(e, runtime.World.TimeUs),
                Api<DroneApi>(EveModule.Drones).Read(e).Status == DroneStatus.Abandoned ? "abandoned" : "alive",
                null, [], [], new(null, null, null), Frozen(new Dictionary<string, double?>())));
        }
    }
}
