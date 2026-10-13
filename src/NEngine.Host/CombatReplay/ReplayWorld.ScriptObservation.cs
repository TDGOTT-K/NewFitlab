using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Turrets;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayWorld
{
    private string ScriptObjectId(string ship, string path)
    {
        // Fit objects share Game's lookup with arbitrary user-supplied hull identities.
        // Prefixes also avoid the replay allocator's drone-/missile- child identities.
        var id = "fit:" + ship + "/" + path;
        while (ships.ContainsKey(id)) id += "#";
        return id;
    }

    internal object ScriptModule(string ship, ReplayModule module)
    {
        var item = setup.Fits[ship].Items.Single(i => i.Path == module.Path);
        var weapon = modules.TryGetValue(ship + "/" + module.Path, out var ordinal)
            && Definition.Modules[ordinal].Kind is ModuleKind.Turret or ModuleKind.Missile;
        var definition = weapon ? Definition.Modules[ordinal] : default;
        var row = weapon ? Kernel.Api<TurretApi>(EveModules.Id(EveModule.Turrets))
            .Read(Definition.Module(ordinal)) : default;
        return new
        {
            id = ScriptObjectId(ship, module.Path), module.Path, item.TypeId, item.GroupId, module.State,
            active = module.State is "active" or "overload", target = module.TargetId,
            // Overload is a fitted setting even while the cycle is inactive; no live toggle exists yet.
            overload = item.State == ModuleState.Overload, charge = module.ChargeTypeId, module.Charges,
            reloadState = module.Reload, module.CycleStartUs, module.CycleUs,
            module.Heat, module.Damaged, module.Blocked,
            canReload = weapon && definition.ReloadCapacity > 0,
            capacity = weapon ? definition.ReloadCapacity : (int?)null,
            reserve = weapon ? row.Reserve : (int?)null,
            readyAtUs = weapon ? row.ReadyAtUs : (long?)null,
        };
    }

    internal object[] ScriptDrones(string ship, ReplayProjection projection)
    {
        var result = new List<object>();
        foreach (var group in setup.Input.Ships.Single(s => s.Id == ship).Fit.Drones)
        {
            var path = "drone:" + group.Index;
            var members = new List<object>();
            var deployed = 0;
            var returning = 0;
            var destroyed = 0;
            string? target = null;
            for (var d = 0; d < Definition.Drones.Length; d++)
            {
                var drone = Definition.Drones[d];
                if (Definition.Ships[drone.Owner].Id != ship || drone.Parameters.FitPath != path) continue;
                var entity = Definition.Drone(d);
                var row = Kernel.Api<DroneApi>(EveModules.Id(EveModule.Drones)).Read(entity);
                if (row.Status == DroneStatus.Deployed)
                { deployed++; target = Definition.Ships[drone.Target].Id; }
                if (row.Status == DroneStatus.Returning) returning++;
                var body = Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space)).Read(entity);
                var hp = Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).Hitpoints(entity, TimeUs);
                if (hp.Hull == 0) destroyed++;
                members.Add(new { id = projection.DroneId(d), state = hp.Hull == 0 ? "destroyed"
                        : row.Status.ToString().ToLowerInvariant(),
                    pos = new { x = body.Position.X, y = body.Position.Y, z = body.Position.Z },
                    vel = new { x = body.Velocity.X, y = body.Velocity.Y, z = body.Velocity.Z },
                    hp = new[] { hp.Shield, hp.Armor, hp.Hull }, row.ReadyAtUs, row.Activations });
            }
            result.Add(new { id = ScriptObjectId(ship, path), path, group.TypeId, group.Count,
                deployed, returning, destroyed, inBay = group.Count - deployed - returning - destroyed, target,
                order = deployed > 0 ? "attack" : returning > 0 ? "recall" : "idle", members });
        }
        return result.ToArray();
    }
}
