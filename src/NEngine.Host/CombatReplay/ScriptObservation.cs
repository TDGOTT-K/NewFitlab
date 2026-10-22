using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host.CombatReplay;

internal sealed record ScriptSnapshot(int Time, string Owner,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Ships, object Events,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<IReadOnlyDictionary<string, object?>>? Stations = null);

internal sealed record ScriptEvent(long TimeUs, string Kind, string? SourceId, string? TargetId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Module = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MemberId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);

/// <summary>The only script projection. Debug replay frames and manifest metadata never cross this boundary.</summary>
internal sealed partial class ScriptObservation(ReplayProjection projection, ReplayWorld world)
{
    internal ScriptSnapshot Build(string owner, ReplayFrame frame)
    {
        var ships = Ships(owner, frame);
        var stations = Stations();
        var objects = ships.Concat(stations ?? []);
        var events = Events(owner, frame, objects);
        return new(frame.Tick, owner, Array.AsReadOnly(ships), events, stations);
    }

    private IReadOnlyDictionary<string, object?>[] Ships(string owner, ReplayFrame frame)
    {
        var hulls = world.Visible(owner).ToHashSet(StringComparer.Ordinal);
        var visible = frame.Entities.Where(e => projection.Info(e.Id).Kind == "ship" ? hulls.Contains(e.Id)
            : e.State is "alive" or "abandoned" && world.CanSee(owner, Point(e.Pos))).ToArray();
        var ids = visible.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var own = visible.Where(e => projection.Info(e.Id) is { Kind: "ship" } i && i.Team == owner).ToArray();
        string? Target(string? id) => id is not null && ids.Contains(id) ? id : null;
        return visible.Select((e, index) =>
        {
            var info = projection.Info(e.Id);
            var mine = info.Team == owner;
            var locked = own.Any(s => s.State == "alive"
                && s.Locks.Any(l => l.TargetId == e.Id && l.State == "locked"));
            var availability = new Dictionary<string, string>(StringComparer.Ordinal);
            var fields = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["id"] = e.Id, ["name"] = info.Name, ["owner"] = info.Team, ["typeId"] = info.TypeId,
                ["kind"] = info.Kind, ["index"] = index, ["state"] = e.State,
                ["pos"] = Vector(e.Pos), ["vel"] = Vector(e.Vel),
                ["relative"] = Frozen(own.Where(s => s.State == "alive")
                    .ToDictionary(s => s.Id, s => Relative(s, e), StringComparer.Ordinal)),
                ["hp"] = mine ? e.Hp : null,
                ["hpPercent"] = e.Hp is not null && (mine || locked) ? Percent(e, info) : null,
                ["cap"] = mine ? e.Cap : null,
                ["signatureRadius"] = mine ? Attribute(e, info, "signatureRadius") : null,
                ["attributes"] = mine ? Frozen(info.Base.Keys.ToDictionary(name => name,
                    name => Attribute(e, info, name), StringComparer.Ordinal)) : null,
                ["maneuver"] = mine && e.Nav is { } nav ? new { action = nav.Mode,
                    target = Target(nav.TargetId), range = nav.Distance } : null,
                ["locks"] = mine ? Frozen(e.Locks.Where(l => l.State == "locked" && ids.Contains(l.TargetId))
                    .Select(l => l.TargetId).ToArray()) : null,
                ["locking"] = mine ? Frozen(e.Locks.Where(l => l.State == "locking" && ids.Contains(l.TargetId))
                    .Select(l => new { l.TargetId, l.StartUs, l.CompleteUs }).ToArray()) : null,
                ["maxLockedTargets"] = mine && info.Kind == "ship" ? projection.MaxLockedTargets(e.Id) : (int?)null,
                ["lockSlotsUsed"] = mine && info.Kind == "ship" ? e.Locks.Count : (int?)null,
                ["modules"] = mine ? Frozen(e.Modules.Where(m => !m.Path.StartsWith("sub:", StringComparison.Ordinal))
                    .ToDictionary(m => Slot(m.Path), m => new { slot = Slot(m.Path),
                    typeId = info.Modules.Single(i => i.Path == m.Path).TypeId, m.State,
                    active = m.State is "active" or "overload", target = Target(m.TargetId),
                    m.Overload, m.OverloadApplied, m.BurnedOut, m.Hitpoints, m.Capacity, m.CanOverload,
                    charge = m.ChargeTypeId, m.Charges,
                    m.CycleStartUs, m.CycleUs, m.Reload, m.Heat, m.Damaged, m.Blocked,
                    m.DesiredActive, m.AutoRepeat, m.Cycling, m.Deactivating }, StringComparer.Ordinal)) : null,
                ["heat"] = mine ? e.Heat : null, ["weaponGroups"] = null,
                ["droneGroups"] = mine && info.Kind == "ship" ? DroneGroups(e, ids) : null,
                ["drones"] = Frozen(visible.Where(d => projection.Info(d.Id) is { Kind: "drone" } di
                    && di.OwnerId == e.Id).Select(d => d.Id).ToArray()),
                ["availability"] = new ReadOnlyDictionary<string, string>(availability),
            };
            if (!mine)
            {
                foreach (var field in new[] { "hp", "cap", "signatureRadius", "maneuver", "locks", "locking",
                    "maxLockedTargets", "lockSlotsUsed", "modules", "heat", "weaponGroups", "attributes",
                    "droneGroups" })
                    availability.Add(field, "notObserved");
                if (!locked || e.Hp is null) availability.Add("hpPercent", "notObserved");
            }
            else
            {
                if (e.Heat.High is null)
                {
                    availability.Add("heat", "unsupported");
                    availability.Add("modules.damaged", "unsupported");
                }
                availability.Add("weaponGroups", "unsupported");
                availability.Add("modules.heat", "unsupported");
                if (e.Hp is null)
                { availability.Add("hp", "unsupported"); availability.Add("hpPercent", "unsupported"); }
                if (e.Nav is null) availability.Add("maneuver", "unsupported");
                if (e.Cap is null) availability.Add("cap", "unsupported");
                if (fields["signatureRadius"] is null) availability.Add("signatureRadius", "unsupported");
            }
            return new ReadOnlyDictionary<string, object?>(fields);
        }).ToArray();
    }

    private IReadOnlyList<IReadOnlyDictionary<string, object?>>? Stations() => world.HasStation
        ? [new Dictionary<string, object?> { ["id"] = world.StationName,
            ["name"] = world.StationName, ["kind"] = "station", ["state"] = "alive" }]
        : null;

    private static object Events(string owner, ReplayFrame frame,
        IEnumerable<IReadOnlyDictionary<string, object?>> objects)
    {
        // Derive endpoints from the complete permitted object projection, including separate Station objects.
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var own = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in objects)
        {
            var id = (string)item["id"]!;
            ids.Add(id);
            // Stations have no owner field and do not qualify as owned ship sources.
            if ((string)item["kind"]! == "ship" && (string)item["owner"]! == owner)
            {
                own.Add(id);
            }
        }

        // A public station endpoint does not make another owner's service activity public.
        // An owned late warp failure survives target loss, with the hidden target stripped below.
        var visible = frame.Events.Where(e => e.Kind == "warpFailed"
            && e.SourceId is not null && own.Contains(e.SourceId)
            || (e.SourceId is not null || e.TargetId is not null)
            && (e.SourceId is null || ids.Contains(e.SourceId)) && (e.TargetId is null || ids.Contains(e.TargetId))
            && (e.Kind == "destroyed" || e.SourceId is not null && own.Contains(e.SourceId))).ToHashSet();

        // Do not forward raw details or sequence. Only approved owner-result codes cross
        // this owner-only command-result boundary; HP/cap, hidden IDs and global counters stay private.
        var droneResults = DroneResults(frame, own, ids);
        return Array.AsReadOnly(frame.Events.Where(e => visible.Contains(e) || droneResults.ContainsKey(e.Seq))
            .Select(e => droneResults.TryGetValue(e.Seq, out var result) ? result
                : new ScriptEvent(e.TimeUs, e.Kind, e.SourceId,
                    e.TargetId is not null && ids.Contains(e.TargetId) ? e.TargetId : null, CommandCode(e)))
            .ToArray());
    }

    private static int? CommandCode(ReplayEvent e)
    {
        if (e.Kind is not ("commandRejected" or "warpFailed")) return null;
        _ = e.Details.TryGetValue("reason", out var reason);
        return reason switch
        {
            "LOCK_LIMIT" => -8, "INSUFFICIENT_CAPACITOR" => -6, "MODULE_OFFLINE" => -103,
            "MODULE_BURNED_OUT" => -104,
            "WARP_LOCAL_DISTANCE_TOO_SHORT" => -9, "TARGET_UNAVAILABLE" => -7, _ => null,
        };
    }

    private static object Vector(IReadOnlyList<double> p) => new { x = p[0], y = p[1], z = p[2] };
    private static string Slot(string path)
    {
        var parts = path.Split(':');
        var rack = parts[0] switch { "high" => "H", "med" => "M", "low" => "L", "rig" => "R",
            _ => throw new InvalidOperationException("Unaddressable fitted rack.") };
        return rack + (int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) + 1)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    private static Vec3 Point(IReadOnlyList<double> p) => new(p[0], p[1], p[2]);
    private static double? Attribute(ReplayEntity e, EntityInfo info, string name) =>
        e.Cur.TryGetValue(name, out var value) ? value : info.Base.GetValueOrDefault(name);
    private static IReadOnlyList<double?> Percent(ReplayEntity e, EntityInfo info) =>
        Frozen(new[] { "shield", "armor", "hull" }.Select((name, i) =>
            Attribute(e, info, name) is > 0 and var capacity ? (double?)(100 * e.Hp![i] / capacity) : null).ToArray());
    private static IReadOnlyList<T> Frozen<T>(T[] values) => Array.AsReadOnly(values);
    private static IReadOnlyDictionary<string, T> Frozen<T>(Dictionary<string, T> values) =>
        new ReadOnlyDictionary<string, T>(values);

    private static object Relative(ReplayEntity observer, ReplayEntity entity)
    {
        var p = Point(entity.Pos) - Point(observer.Pos);
        var v = Point(entity.Vel) - Point(observer.Vel);
        var distance = p.Length();
        // Cross-product magnitude avoids cancellation in |v|² - radial² near parallel motion.
        var cross = new Vec3(p.Y * v.Z - p.Z * v.Y, p.Z * v.X - p.X * v.Z, p.X * v.Y - p.Y * v.X);
        double? transversal = distance > 0 ? cross.Length() / distance : null;
        double? angular = distance > 0 ? transversal / distance : null;
        return new { distance, transversal, angular,
            availability = distance > 0 ? null : new { transversal = "notObserved", angular = "notObserved" } };
    }
}
