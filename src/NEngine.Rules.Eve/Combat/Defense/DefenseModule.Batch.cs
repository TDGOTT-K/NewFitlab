using System;
using System.Collections.Generic;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Defense;

/// <summary>One damage command waiting for this boundary's batch. Arrival is its position in the buffer.</summary>
internal readonly record struct Hit(EntityId Source, EntityId Target, long Cause, double Amount,
    DamageVector Weights, int Arrival);

internal sealed partial class DefenseModule
{
    /// <summary>
    /// Frozen Boundary.cs:385-429 for layered ships. Work is O(h log h) in this boundary's hits h, never O(ships):
    /// sorting by (target, arrival) yields the frozen target order (ordinal = ship index) with every group already
    /// in arrival order. Per target: one DamageRequested per hit in arrival order; one DamageAdjusted with the
    /// requested sum times the damage-taken multiplier; then the packet vector summed in (source id, cause id)
    /// ordinal order, re-sorting just that group.
    /// </summary>
    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var batch = hits.Items;
        batch.Sort(TargetThenArrival.Instance);
        for (var start = 0; start < batch.Length;)
        {
            var end = start + 1;
            while (end < batch.Length && batch[end].Target == batch[start].Target) end++;
            Resolve(batch[start..end], context);
            start = end;
        }
        hits.Clear();
    }

    private void Resolve(Span<Hit> group, ModuleContext context)
    {
        var target = group[0].Target;
        if (!api.InSpace(target)) return;
        var now = context.TimeUs;
        var ship = definition.ShipOf(target);
        var requested = 0d;
        for (var i = 0; i < group.Length; i++)
        {
            context.Emit((int)EveEvent.DamageRequested, group[i].Source, target, EntityId.None, group[i].Amount,
                group[i].Cause);
            requested += group[i].Amount;
        }
        context.Emit((int)EveEvent.DamageAdjusted, EntityId.None, target, EntityId.None,
            requested * ship.DamageTakenMultiplier, reason: (int)EveReason.ModeDamageTaken);
        group.Sort(SourceThenCause.Instance);
        var vector = DamageVector.Zero;
        for (var i = 0; i < group.Length; i++)
            vector += group[i].Weights.Scale(group[i].Amount).Scale(ship.DamageTakenMultiplier);
        var before = api.Hitpoints(target, now);
        var after = LayeredDamage.Apply(before, ship.Shield.Resonances, ship.Armor.Resonances, ship.Hull.Resonances,
            vector);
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
        var applied = 0d + (before.Shield - after.Shield) + (before.Armor - after.Armor) + (before.Hull - after.Hull);
        context.Emit((int)EveEvent.LayeredDamageResolved, EntityId.None, target, EntityId.None, applied);
        if (after.Hull == 0) throw new EveCapabilityGapException("ship-destruction");
    }

    /// <summary>Frozen <c>GroupBy(TargetId).OrderBy(Key, Ordinal)</c>; arrival keeps emission order.</summary>
    private sealed class TargetThenArrival : IComparer<Hit>
    {
        public static readonly TargetThenArrival Instance = new();

        public int Compare(Hit a, Hit b)
        {
            var order = a.Target.Index.CompareTo(b.Target.Index);
            return order != 0 ? order : a.Arrival.CompareTo(b.Arrival);
        }
    }

    /// <summary>
    /// Frozen <c>OrderBy(SourceId, Ordinal).ThenBy(CauseId, Ordinal)</c>. Ship index is the ordinal order of
    /// ship ids; causes are decimal sequence text, compared through <see cref="EveSequence.OrdinalKey"/>.
    /// </summary>
    private sealed class SourceThenCause : IComparer<Hit>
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
