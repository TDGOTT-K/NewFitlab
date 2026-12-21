using System.Collections.Immutable;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Admission.Combat;

public static partial class CombatAdmission
{
    private static ShipDefinition Ship(AdmissionReader read, CombatShipInput s, int ordinal,
        Dictionary<string, int> shipIndex)
    {
        read.Scope($"ships[{s.Id}]");
        read.Require(!string.IsNullOrEmpty(s.Team), CombatAdmissionError.Identity, "team");
        // Motion is not migrated (T201): a moving ship would silently diverge from the oracle.
        read.Require(s.Velocity == Vec3.Zero, CombatAdmissionError.Unsupported, "velocity");
        var position = read.Point(s.Position, "position");
        var capacitor = Recharge(read, s.CapacitorCapacity, s.CapacitorRechargeSeconds, "capacitor");
        var shield = Layer(read, s.Shield, "shield");
        var armor = Layer(read, s.Armor, "armor");
        var hull = Layer(read, s.Hull, "hull");
        read.Require(hull.Hitpoints > 0, CombatAdmissionError.Value, "hull.hitpoints");
        var definition = new ShipDefinition(s.Id, s.Team, position, s.Velocity,
            read.Positive(s.SignatureRadius, "signatureRadius"), read.Number(s.LockRange, "lockRange"),
            read.Positive(s.DamageTakenMultiplier, "damageTakenMultiplier"), capacitor,
            read.Number(s.Capacitor, "capacitor.amount", 0, capacitor.Capacity),
            Recharge(read, shield.Capacity, s.ShieldRechargeSeconds, "shield"), shield, armor, hull,
            Locks(read, s, ordinal, shipIndex));
        return definition;
    }

    /// <summary>Frozen RechargeMath.Check: capacity in [0, 1e9]; a positive capacity needs positive seconds.</summary>
    private static RechargeDefinition Recharge(AdmissionReader read, double capacity, double seconds, string field)
    {
        read.Number(capacity, field + ".capacity");
        read.Number(seconds, field + ".rechargeSeconds");
        read.Require(capacity == 0 || seconds > 0, CombatAdmissionError.Value, field + ".rechargeSeconds");
        return new(capacity, seconds);
    }

    private static LayerDefinition Layer(AdmissionReader read, CombatLayerInput layer, string field)
    {
        var capacity = read.Number(layer.Capacity, field + ".capacity");
        return new(capacity, read.Number(layer.Hitpoints, field + ".hitpoints", 0, capacity),
            read.Resonances(layer.Resonances, field + ".resonances"));
    }

    private static ImmutableArray<int> Locks(AdmissionReader read, CombatShipInput s, int ordinal,
        Dictionary<string, int> shipIndex)
    {
        read.Require(s.LockedTargets.Count <= LockRow.Slots, CombatAdmissionError.Target, "lockedTargets");
        var locks = ImmutableArray.CreateBuilder<int>(s.LockedTargets.Count);
        for (var i = 0; i < s.LockedTargets.Count && !read.Failed; i++)
        {
            var known = shipIndex.TryGetValue(s.LockedTargets[i], out var target);
            read.Require(known && target != ordinal && !locks.Contains(target), CombatAdmissionError.Target,
                $"lockedTargets[{i}]");
            locks.Add(target);
        }
        return locks.ToImmutable();
    }
}
