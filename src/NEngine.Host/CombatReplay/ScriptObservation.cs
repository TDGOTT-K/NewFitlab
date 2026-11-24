using System.Collections.ObjectModel;
using System.Numerics;
using System.Text.Json.Serialization;
using NEngine.Rules.Eve.Combat;
using NEngine.Scripting;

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

internal sealed class ScriptRelative(double distance, double? transversal, double? angular, object? availability)
{
    public double Distance { get; } = distance;
    public double? Transversal { get; } = transversal;
    public double? Angular { get; } = angular;
    public object? Availability { get; } = availability;
}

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
        var alive = own.Where(s => s.State == "alive").ToArray();
        var lockedIds = alive.SelectMany(s => s.Locks).Where(l => l.State == "locked")
            .Select(l => l.TargetId).ToHashSet(StringComparer.Ordinal);
        var drones = visible.Where(d => projection.Info(d.Id).Kind == "drone")
            .ToLookup(d => projection.Info(d.Id).OwnerId);
        string? Target(string? id) => id is not null && ids.Contains(id) ? id : null;
        return visible.Select((e, index) =>
        {
            var info = projection.Info(e.Id);
            var mine = info.Team == owner;
            var locked = lockedIds.Contains(e.Id);
            var signature = mine ? Attribute(e, info, "signatureRadius") : null;
            var fields = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["id"] = e.Id, ["name"] = info.Name, ["owner"] = info.Team, ["typeId"] = info.TypeId,
                ["kind"] = info.Kind, ["index"] = index, ["state"] = e.State,
                ["pos"] = Vector(e.Pos), ["vel"] = Vector(e.Vel),
                ["relative"] = Frozen(alive.ToDictionary(s => s.Id, s => Relative(s, e), StringComparer.Ordinal)),
                ["hp"] = mine ? e.Hp : null,
                ["hpPercent"] = e.Hp is not null && (mine || locked) ? Percent(e, info) : null,
                ["cap"] = mine ? e.Cap : null,
                ["signatureRadius"] = signature,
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
                ["modules"] = mine ? Modules(e, ids) : null,
                ["heat"] = mine ? e.Heat : null, ["weaponGroups"] = null,
                ["droneGroups"] = mine && info.Kind == "ship" ? DroneGroups(e, ids) : null,
                ["drones"] = Frozen(drones[e.Id].Select(d => d.Id).ToArray()),
                ["availability"] = Availability(e, mine, locked, signature),
            };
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
            && e.Kind != "radialPulseResolved"
            && (e.SourceId is null || ids.Contains(e.SourceId)) && (e.TargetId is null || ids.Contains(e.TargetId))
            && (e.Kind == "destroyed" || e.SourceId is not null && own.Contains(e.SourceId))).ToHashSet();

        // Do not forward raw details or sequence. Only approved owner-result codes cross
        // this owner-only command-result boundary; HP/cap, hidden IDs and global counters stay private.
        var droneResults = DroneResults(frame, own, ids);
        return Array.AsReadOnly(frame.Events.Where(e => e.Kind is not ("radialPulseHit" or "displacementCompleted")
                && (visible.Contains(e) || droneResults.ContainsKey(e.Seq)))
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
            "RELOAD_IN_PROGRESS" or "CYCLE_IN_PROGRESS" => -4,
            "MAGAZINE_FULL" => -8, "NO_RESERVE_AMMO" => -6,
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
        var targetVelocity = Point(entity.Vel);
        var observerVelocity = Point(observer.Vel);
        var v = targetVelocity - observerVelocity;
        var distance = SampledDistance.Measure(p.X, p.Y, p.Z, out var useHypot);
        if (!(distance > 0))
            return new ScriptRelative(distance, null, null,
                new { transversal = "notObserved", angular = "notObserved" });

        if ((double.IsInfinity(v.X) || double.IsInfinity(v.Y) || double.IsInfinity(v.Z)) && double.IsFinite(distance))
        {
            var speed = TransversalAfterOverflow(p, targetVelocity, observerVelocity, distance);
            return new ScriptRelative(distance, speed, speed / distance, null);
        }

        // Cross-product magnitude avoids cancellation in |v|² - radial² near parallel motion.
        // Normalize the exceptional offset first so it doesn't overflow or underflow the cross product.
        var transversal = useHypot
            ? Hypot(Vec3.Cross(new(p.X / distance, p.Y / distance, p.Z / distance), v))
            : Transversal(p, v, distance);
        return new ScriptRelative(distance, transversal, transversal / distance, null);
    }

    private static double Transversal(Vec3 p, Vec3 v, double distance)
    {
        var cross = Vec3.Cross(p, v);
        var squared = SampledDistance.Squared(cross.X, cross.Y, cross.Z);
        if (double.IsNormal(squared)) return Math.Sqrt(squared) / distance;

        // Keep stationary pairs on the fast path. At distances >= 1 the division
        // cannot amplify an underflowed cross product.
        if (cross == Vec3.Zero && (v == Vec3.Zero || distance >= 1)) return 0;

        // Hypot keeps the original cross product when only its square went out of range.
        var magnitude = Hypot(cross);
        if (double.IsNormal(magnitude) || (distance >= 1 && double.IsFinite(magnitude)))
            return magnitude / distance;

        // Scale the offset by an exact power of two when the cross magnitude itself
        // overflows or a short distance would amplify underflow in the cross components.
        // Keep the scaled short offset at least one to avoid rounding half of double.Epsilon
        // to zero. For distances at least one, keep the scaled offset below one to avoid overflow.
        var scale = Math.ScaleB(1, -Math.ILogB(distance) - (distance < 1 ? 0 : 1));
        var scaledCross = Vec3.Cross(p * scale, v);
        return Hypot(scaledCross) / (distance * scale);
    }

    private const int BinaryUnitExponent = -1074; // double.Epsilon is 2^-1074.

    private static double TransversalAfterOverflow(Vec3 p, Vec3 target, Vec3 observer, double distance)
    {
        // Use exact integer multiples of double.Epsilon so radial terms cancel even when the
        // relative velocity exceeds double.MaxValue, and tiny transverse terms survive.
        var vx = BinaryUnits(target.X) - BinaryUnits(observer.X);
        var vy = BinaryUnits(target.Y) - BinaryUnits(observer.Y);
        var vz = BinaryUnits(target.Z) - BinaryUnits(observer.Z);
        var px = BinaryUnits(p.X);
        var py = BinaryUnits(p.Y);
        var pz = BinaryUnits(p.Z);
        var x = py * vz - pz * vy;
        var y = pz * vx - px * vz;
        var z = px * vy - py * vx;
        var squared = x * x + y * y + z * z;

        // Take the square root at a safe scale. An even shift keeps the scale of the
        // root an exact power of two, with guard bits retained before conversion to double.
        var shift = Math.Max(0, (int)squared.GetBitLength() - 62) & ~1;
        var distanceExponent = Math.ILogB(distance);
        var scaledDistance = Math.ScaleB(distance, -distanceExponent);
        var scaledSpeed = Math.Sqrt((ulong)(squared >> shift)) / scaledDistance;
        return Math.ScaleB(scaledSpeed, shift / 2 + 2 * BinaryUnitExponent - distanceExponent);
    }

    private static BigInteger BinaryUnits(double value)
    {
        if (value == 0) return BigInteger.Zero;
        var exponent = Math.Max(BinaryUnitExponent, Math.ILogB(value) - 52);
        return new BigInteger(Math.ScaleB(value, -exponent)) << (exponent - BinaryUnitExponent);
    }

    private static double Hypot(Vec3 p) => SampledDistance.Hypot(p.X, p.Y, p.Z);
}
