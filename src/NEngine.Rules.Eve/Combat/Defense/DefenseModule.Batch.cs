using System;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Defense;

internal sealed partial class DefenseModule
{
    /// <summary>
    /// Frozen Boundary.cs:385-429 for layered ships. Targets in ordinal order (= ship index). Per target:
    /// one DamageRequested per hit in arrival order; one DamageAdjusted with the requested sum times the
    /// damage-taken multiplier; then the packet vector summed in (source id, cause id) ordinal order.
    /// </summary>
    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var now = context.TimeUs;
        for (var t = 0; t < definition.Ships.Length; t++)
        {
            var target = definition.Ship(t);
            var count = Collect(target);
            if (count == 0 || !api.InSpace(target)) continue;
            var ship = definition.Ships[t];
            for (var i = 0; i < count; i++)
                context.Emit((int)EveEvent.DamageRequested, group[i].Source, target, EntityId.None, group[i].Amount,
                    group[i].Cause);
            var requested = 0d;
            for (var i = 0; i < count; i++) requested += group[i].Amount;
            context.Emit((int)EveEvent.DamageAdjusted, EntityId.None, target, EntityId.None,
                requested * ship.DamageTakenMultiplier, reason: (int)EveReason.ModeDamageTaken);
            Array.Sort(group, 0, count, SourceThenCause.Instance);
            var vector = DamageVector.Zero;
            for (var i = 0; i < count; i++)
                vector += DamageVector.From(group[i].Amount, group[i].Profile).Scale(ship.DamageTakenMultiplier);
            var before = api.Hitpoints(target, now);
            var after = LayeredDamage.Apply(before, ship.Shield.Resonances, ship.Armor.Resonances,
                ship.Hull.Resonances, vector);
            var row = rows.Read(target);
            // Frozen ResourceSystem.ShieldChanged: re-anchor only when the shield value actually changed.
            var shieldChanged = after.Shield != before.Shield;
            rows.Write(target, row with
            {
                ShieldAnchor = shieldChanged ? after.Shield : row.ShieldAnchor,
                ShieldAnchorUs = shieldChanged ? now : row.ShieldAnchorUs,
                Armor = after.Armor, Hull = after.Hull,
            });
            // Frozen AppliedHitpoints: Sum over layers of (before - after), summed from zero in layer order.
            var appliedHitpoints = 0d + (before.Shield - after.Shield) + (before.Armor - after.Armor)
                + (before.Hull - after.Hull);
            context.Emit((int)EveEvent.LayeredDamageResolved, EntityId.None, target, EntityId.None,
                appliedHitpoints);
            if (after.Hull == 0) throw new EveCapabilityGapException("ship-destruction");
        }
        hitCount = 0;
    }

    private int Collect(EntityId target)
    {
        var count = 0;
        for (var i = 0; i < hitCount; i++)
            if (hits[i].Target == target) group[count++] = hits[i];
        return count;
    }

    /// <summary>
    /// Frozen <c>OrderBy(SourceId, Ordinal).ThenBy(CauseId, Ordinal)</c>. Ship index is the ordinal order of
    /// ship ids; causes are decimal sequence text, compared through <see cref="EveSequence.OrdinalKey"/>.
    /// </summary>
    private sealed class SourceThenCause : System.Collections.Generic.IComparer<Hit>
    {
        public static readonly SourceThenCause Instance = new();

        public int Compare(Hit a, Hit b)
        {
            var order = a.Source.Index.CompareTo(b.Source.Index);
            if (order != 0) return order;
            order = EveSequence.OrdinalKey(a.Cause).CompareTo(EveSequence.OrdinalKey(b.Cause));
            return order != 0 ? order : a.Arrival.CompareTo(b.Arrival);
        }
    }
}
