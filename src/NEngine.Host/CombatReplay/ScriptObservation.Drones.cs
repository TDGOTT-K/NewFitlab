using System.Collections.ObjectModel;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ScriptObservation
{
    private IReadOnlyDictionary<string, object> DroneGroups(ReplayEntity carrier, HashSet<string> visible)
    {
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var group in carrier.DroneGroups ?? [])
        {
            var ordinal = 0;
            while (world.Definition.Ships[world.Definition.Drones[ordinal].Owner].Id != carrier.Id
                || world.Definition.Drones[ordinal].Parameters.FitPath != group.Path) ordinal++;
            var parameters = world.Definition.Drones[ordinal].Parameters;
            string? Target(string? id) => id is not null && visible.Contains(id) ? id : null;
            // Keep order/status when a target is hidden, but never leak its identity or location.
            var availability = new ReadOnlyDictionary<string, string>(group.TargetId is not null
                && Target(group.TargetId) is null
                    ? new Dictionary<string, string> { ["target"] = "notObserved" } : new Dictionary<string, string>());
            result.Add(group.Path, new
            {
                group.Path, group.Status, group.Order, target = Target(group.TargetId), availability,
                members = Array.AsReadOnly(group.Members.Select(m => new
                {
                    m.Id, m.Status, target = Target(m.TargetId),
                    availability = new ReadOnlyDictionary<string, string>(m.TargetId is not null
                        && Target(m.TargetId) is null ? new Dictionary<string, string> { ["target"] = "notObserved" }
                            : new Dictionary<string, string>()),
                }).ToArray()),
                group.OccupiedActive, group.OccupiedBandwidth, group.ActiveLimit, group.BandwidthLimit,
                parameters.ControlRange, memberBandwidth = parameters.Bandwidth,
            });
        }
        return new ReadOnlyDictionary<string, object>(result);
    }

    private static Dictionary<long, ScriptEvent> DroneResults(ReplayFrame frame, HashSet<string> own,
        HashSet<string> visible)
    {
        var members = frame.Entities.Where(e => own.Contains(e.Id))
            .SelectMany(e => (e.DroneGroups ?? []).SelectMany(g => g.Members.Select(m =>
                (m.Id, Carrier: e.Id, Group: g.Path))))
            .ToDictionary(m => m.Id, StringComparer.Ordinal);
        var results = new Dictionary<long, ScriptEvent>();
        foreach (var e in frame.Events)
        {
            if (e.Kind is not ("commandApplied" or "commandRejected")
                || !e.Details.TryGetValue("memberId", out var value)
                || value is not string id || !members.TryGetValue(id, out var member)) continue;
            var target = e.SourceId == id && e.TargetId is not null && visible.Contains(e.TargetId)
                ? e.TargetId : null;
            var reason = (string?)e.Details["reason"];
            var code = e.Kind == "commandApplied" ? 0 : reason switch
            {
                "DRONE_ACTIVE_LIMIT" or "DRONE_BANDWIDTH" => -8,
                "DRONE_OWNER_LOCK_REQUIRED" => -102,
                "DRONE_CONTROL_RANGE" or "DRONE_TARGET_CONTROL_RANGE" => -9,
                "TARGET_UNAVAILABLE" => -7,
                "DRONE_DESTROYED" => -6,
                "DRONE_NOT_DEPLOYED" or "DRONE_ALREADY_DEPLOYED" or "DRONE_RETURNING" => -4,
                "SOURCE_UNAVAILABLE" or "DRONE_UNCONTROLLED" => -4,
                _ => (int?)null,
            };
            results.Add(e.Seq, new(e.TimeUs, e.Kind, member.Carrier, target,
                code, member.Group, id, reason));
        }
        return results;
    }
}
