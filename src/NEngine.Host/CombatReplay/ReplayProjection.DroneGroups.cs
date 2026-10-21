using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private IReadOnlyList<ReplayDroneGroup>? DroneGroups(int owner)
    {
        var roster = Enumerable.Range(0, runtime.Definition.Drones.Length)
            .Where(d => runtime.Definition.Drones[d].Owner == owner).ToArray();
        if (roster.Length == 0) return null;
        var api = Api<DroneApi>(NEngine.Rules.Eve.Combat.EveModule.Drones);
        var result = new List<ReplayDroneGroup>();
        foreach (var group in roster.GroupBy(d => runtime.Definition.Drones[d].Parameters.FitPath))
        {
            var members = group.Select(d =>
            {
                var row = api.Read(runtime.Definition.Drone(d));
                return new ReplayDroneMember(droneInfos[d].Id, row.Status switch
                {
                    DroneStatus.InBay => "inBay", DroneStatus.Deployed => "deployed",
                    DroneStatus.Returning => "returning", DroneStatus.Abandoned => "abandoned", _ => "destroyed",
                }, row.Task == 1 ? runtime.Definition.Ships[row.Target].Id : null);
            }).ToArray();
            var targets = members.Select(m => m.TargetId).Distinct().ToArray();
            var target = targets.Length == 1 ? targets[0] : null;
            var statuses = members.Select(m => m.Status).Distinct().ToArray();
            var status = statuses.Length == 1 ? statuses[0] : "mixed";
            var order = group.All(d => api.Read(runtime.Definition.Drone(d)).Task == 3) ? "returnAndOrbit"
                : status == "returning" ? "returnToBay" : target is not null ? "engage"
                : status == "deployed" && group.All(d => api.Read(runtime.Definition.Drone(d)).Task == 0)
                    ? "launch" : null;
            if (target is not null) status = "engaging";
<<<<<<< HEAD
            var occupied = group.Where(d => api.Read(runtime.Definition.Drone(d)).Status
                is DroneStatus.Deployed or DroneStatus.Returning).ToArray();
=======
            var occupied = group.Where(d => api.OccupiesResources(runtime.Definition.Drone(d))).ToArray();
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
            var p = runtime.Definition.Drones[group.First()].Parameters;
            result.Add(new(group.Key, status, order, target, Array.AsReadOnly(members), occupied.Length,
                occupied.Sum(d => runtime.Definition.Drones[d].Parameters.Bandwidth), p.ActiveLimit, p.BandwidthLimit));
        }
        return result.AsReadOnly();
    }
}
