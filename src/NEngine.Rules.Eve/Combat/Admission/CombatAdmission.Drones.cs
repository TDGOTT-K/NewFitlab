using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Drones(CombatShipInput[] inputs, CombatShipInput[] ships,
        Dictionary<string, int> shipIndex, List<FittedModule> modules,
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
            location = $"ships[{input.Id}].drone";
            if (!shipIndex.TryGetValue(p.Owner, out var owner) || !shipIndex.TryGetValue(p.Target, out var target)
                || owner == target || ships[owner].Team != input.Team || input.DroneFit is not null
                || input.Motion is not null || !HasLock(ships[owner], p.Target)
                || input.LockedTargets.Count != 0 || input.Modules.Count != 1)
                return CombatAdmissionError.Target;
            // This slice captures a stationary carrier; moving-carrier docking needs its own reference.
            if (ships[owner].Motion is not null) return CombatAdmissionError.UnsupportedMotion;
            if (p.RecallAtUs < 1_000_000 || p.RecallAtUs > 3_600_000_000 || p.RecallAtUs % 1_000_000 != 0
                || !Positive(p.BandwidthMegabits) || !Positive(p.MaxSpeed) || !Positive(p.CruiseSpeed)
                || !Positive(p.Mass) || !Positive(p.Inertia) || !Positive(p.Mass * p.Inertia / 1_000_000)
                || !Positive(p.ChaseDistance) || !Positive(p.FlyRange) || !Positive(p.DockRange)
                || !Positive(p.DockSpeed) || input.Position != ships[owner].Position
                || input.Velocity != ships[owner].Velocity || input.Modules[0].Target != p.Target)
                return CombatAdmissionError.Value;
            var fit = ships[owner].DroneFit;
            if (fit?.Program is null) return CombatAdmissionError.Value;
            foreach (var issue in fit.Evaluate().Issues)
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
                if (modules[m].Drone == i) weapon = m;
            if (weapon < 0) return CombatAdmissionError.Value;
            drones[i] = new(input.Id, owner, target, weapon, p);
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
