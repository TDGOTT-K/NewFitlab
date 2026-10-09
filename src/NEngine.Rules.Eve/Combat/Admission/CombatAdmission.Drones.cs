using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Drones(CombatShipInput[] ships, Dictionary<string, int> identities,
        List<FittedModule> modules, out DroneDefinition?[] drones, out string location)
    {
        drones = [];
        location = "drones";
        var bandwidth = new double[ships.Length];
        var counts = new int[ships.Length];
        for (var i = 0; i < ships.Length; i++)
        {
            if (ships[i].Drone is not { } p) continue;
            if (drones.Length == 0) drones = new DroneDefinition?[ships.Length];
            location = $"ships[{ships[i].Id}].drone";
            if (!identities.TryGetValue(p.Owner, out var owner) || owner == i || ships[owner].Drone is not null
                || ships[owner].Team != ships[i].Team || ships[i].DroneFit is not null || ships[i].Motion is not null
                || !identities.TryGetValue(p.Target, out var target) || target == i || target == owner
                || ships[target].Drone is not null || !HasLock(ships[owner], p.Target)
                || ships[i].LockedTargets.Count != 0 || ships[i].Modules.Count != 1)
                return CombatAdmissionError.Target;
            // This slice captures a stationary carrier; moving-carrier docking needs its own reference.
            if (ships[owner].Motion is not null) return CombatAdmissionError.UnsupportedMotion;
            if (p.RecallAtUs < 1_000_000 || p.RecallAtUs > 3_600_000_000 || p.RecallAtUs % 1_000_000 != 0
                || !Positive(p.BandwidthMegabits) || ships[i].Position != ships[owner].Position
                || ships[i].Velocity != ships[owner].Velocity || ships[i].Modules[0].Target != p.Target)
                return CombatAdmissionError.Value;
            var fit = ships[owner].DroneFit;
            if (fit?.Program is null) return CombatAdmissionError.Value;
            var evaluated = fit.Evaluate();
            foreach (var issue in evaluated.Issues)
                if (issue.Severity == IssueSeverity.Error) return CombatAdmissionError.Value;
            var item = -1;
            foreach (var fitted in fit.Items)
                if (fitted.Kind == ItemKind.Drone && fitted.GroupId == 100 && fitted.Path == p.FitPath)
                    item = fitted.Index;
            if (item < 0 || !fit.Slots.TryGetValue(new(item, 1272), out var usage)
                || !fit.Slots.TryGetValue(new(1, 1271), out var limit)
                || !fit.Slots.TryGetValue(new(0, 352), out var countLimit)) return CombatAdmissionError.Value;
            var groupCount = 1;
            for (var previous = 0; previous < i; previous++)
                if (drones[previous] is { } deployed && deployed.Owner == owner
                    && deployed.Parameters.FitPath == p.FitPath) groupCount++;
            if (groupCount > fit.Items[item].DroneCount) return CombatAdmissionError.Capacity;
            var attributes = new AttributeState(fit.Program);
            if (attributes.Get(usage) != p.BandwidthMegabits) return CombatAdmissionError.Value;
            bandwidth[owner] += attributes.Get(usage);
            counts[owner]++;
            if (bandwidth[owner] > attributes.Get(limit) || counts[owner] > attributes.Get(countLimit))
                return CombatAdmissionError.Capacity;
            var weapon = -1;
            for (var m = 0; m < modules.Count; m++)
                if (modules[m].Ship == i) weapon = m;
            if (weapon < 0 || !evaluated.Items.TryGetValue(fit.Items[item].Path!, out var droneAttributes))
                return CombatAdmissionError.Value;
            var maxSpeed = droneAttributes.GetValueOrDefault(37);
            var cruiseSpeed = droneAttributes.GetValueOrDefault(508);
            var mass = droneAttributes.GetValueOrDefault(4);
            var inertia = droneAttributes.GetValueOrDefault(70);
            var chaseDistance = droneAttributes.GetValueOrDefault(665);
            var flyRange = droneAttributes.GetValueOrDefault(416);
            if (!Positive(maxSpeed) || !Positive(cruiseSpeed) || !Positive(mass) || !Positive(inertia)
                || !Positive(mass * inertia / 1_000_000) || !Positive(chaseDistance) || !Positive(flyRange))
                return CombatAdmissionError.Value;
            var damageProfile = new DamageVector(droneAttributes.GetValueOrDefault(114),
                droneAttributes.GetValueOrDefault(116), droneAttributes.GetValueOrDefault(117),
                droneAttributes.GetValueOrDefault(118));
            var profileTotal = damageProfile.Em + damageProfile.Explosive + damageProfile.Kinetic
                + damageProfile.Thermal;
            damageProfile = new(damageProfile.Em / profileTotal, damageProfile.Explosive / profileTotal,
                damageProfile.Kinetic / profileTotal, damageProfile.Thermal / profileTotal);
            modules[weapon] = new(modules[weapon].Id, modules[weapon].Ship, ModuleKind.Turret,
                modules[weapon].Active, modules[weapon].Target,
                droneAttributes[64] * (droneAttributes.GetValueOrDefault(114)
                    + droneAttributes.GetValueOrDefault(116) + droneAttributes.GetValueOrDefault(117)
                    + droneAttributes.GetValueOrDefault(118)),
                checked((long)(droneAttributes[51] * 1000)), droneAttributes[54], 0,
                damageProfile,
                droneAttributes[160], droneAttributes[620], droneAttributes[158], 0, 0, 0, 0, false, 0,
                RepairLayer.Armor, 0, false, modules[weapon].HitSample);
            drones[i] = new(owner, target, weapon, new(p.RecallAtUs, maxSpeed, cruiseSpeed,
                mass, inertia, chaseDistance, flyRange, p.FitPath));
        }
        location = "";
        return CombatAdmissionError.None;
    }

    private static bool HasLock(CombatShipInput ship, string target)
    {
        for (var i = 0; i < ship.LockedTargets.Count; i++)
            if (ship.LockedTargets[i] == target) return true;
        return false;
    }
}
