using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Drones(CombatShipInput[] inputs, CombatShipInput[] ships,
        ShipDefinition[] owners,
        Dictionary<string, int> shipIndex, List<FittedModule> modules,
        IReadOnlyDictionary<CompiledFit, FitResult> results,
        out DroneDefinition[] drones, out string location)
    {
        drones = new DroneDefinition[inputs.Length];
        location = "drones";
        var bandwidth = new double[ships.Length];
        var counts = new int[ships.Length];
        for (var i = 0; i < inputs.Length; i++)
        {
            var input = inputs[i];
            var p = input.Drone!;
            var runtime = p.InitialStatus is not null;
            var initialStatus = p.InitialStatus switch
            {
                null or "deployed" => DroneStatus.Deployed,
                "in_bay" => DroneStatus.InBay,
                _ => (DroneStatus)byte.MaxValue,
            };
            var target = -1;
            location = $"ships[{input.Id}].drone";
            if (!shipIndex.TryGetValue(p.Owner, out var owner)
                || (p.Target is not null && !shipIndex.TryGetValue(p.Target, out target))
                || (!runtime && p.Target is null) || owner == target
                || ships[owner].Team != input.Team || input.DroneFit is not null
                || input.Motion is not null || (p.Target is not null && !HasLock(ships[owner], p.Target))
                || input.LockedTargets.Count != 0 || input.Modules.Count != 1)
                return CombatAdmissionError.Target;
            // This slice captures a stationary carrier; moving-carrier docking needs its own reference.
            if (ships[owner].Motion is not null) return CombatAdmissionError.UnsupportedMotion;
            if ((!runtime && (p.RecallAtUs < 1_000_000 || p.RecallAtUs > 3_600_000_000
                    || p.RecallAtUs % 1_000_000 != 0))
                || (initialStatus is not (DroneStatus.InBay or DroneStatus.Deployed))
                || (initialStatus == DroneStatus.InBay && p.Target is not null)
                || !Positive(p.BandwidthMegabits) || input.Position != ships[owner].Position
                || input.Velocity != ships[owner].Velocity || input.Modules[0].Target != p.Target)
                return CombatAdmissionError.Value;
            var fit = ships[owner].DroneFit;
            if (fit?.Program is null) return CombatAdmissionError.Value;
            var evaluated = results[fit];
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
            if (initialStatus == DroneStatus.Deployed)
            {
                bandwidth[owner] += attributes.Get(usage);
                counts[owner]++;
            }
            if (bandwidth[owner] > attributes.Get(limit) || counts[owner] > attributes.Get(countLimit))
                return CombatAdmissionError.Capacity;
            var weapon = -1;
            for (var m = 0; m < modules.Count; m++)
                if (modules[m].Drone == i) weapon = m;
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
                RepairLayer.Armor, 0, false, modules[weapon].HitSample, null, modules[weapon].Drone);
            if (ReferenceEquals(owners[owner].Fitted?.Program, fit.Program))
            {
                int[] liveAttributes = [51, 54, 160, 620, 158, 64, 114, 116, 117, 118,
                    37, 508, 665, 416, 1272];
                var liveSlots = new int[liveAttributes.Length];
                for (var a = 0; a < liveAttributes.Length; a++)
                    liveSlots[a] = fit.Slots.TryGetValue(new(item, liveAttributes[a]), out var slot) ? slot : -1;
                modules[weapon] = modules[weapon] with { LiveSource = new(liveAttributes, liveSlots) };
            }
            drones[i] = new(input.Id, owner, target, weapon, new(p.RecallAtUs, maxSpeed, cruiseSpeed,
                mass, inertia, chaseDistance, flyRange, DroneLifecyclePolicy.DockRange,
                DroneLifecyclePolicy.DockSpeed, p.FitPath, runtime, initialStatus,
                attributes.Get(usage), attributes.Get(limit), checked((int)attributes.Get(countLimit)),
                evaluated.Items["char"].GetValueOrDefault(458), droneAttributes.GetValueOrDefault(161)));
            if (modules[weapon].LiveSource is not null)
                drones[i] = drones[i] with { Carrier = new([458, 352, 1271],
                    [fit.Slots[new(0, 458)], countLimit, limit]) };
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
