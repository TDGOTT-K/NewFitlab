using System.Collections.Generic;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Defense;

internal sealed partial class DefenseModule
{
    /// <summary>
    /// Frozen Boundary.cs:385-429: targets in ordinal order; requests in arrival order; then vector summation
    /// in source/cause order. Only this boundary's hits are visited, including when most ships are idle.
    /// </summary>
    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        work.Batches++;
        work.Hits += hits.Count;
        hits.Sort(targetOrder);
        var first = 0;
        while (first < hits.Count)
        {
            var end = first + 1;
            while (end < hits.Count && hits[end].Target == hits[first].Target) end++;
            ResolveTarget(first, end, context);
            first = end;
        }
        hits.Clear();
    }

    private void ResolveTarget(int first, int end, ModuleContext context)
    {
        work.Targets++;
        var target = hits[first].Target;
        if (!api.InSpace(target)) return;
        var now = context.TimeUs;
        if (api.Station is not null && api.Station.Invulnerable(target, now)) return;
        var ship = definition.Body(target.Index);
        var requested = 0d;
        for (var i = first; i < end; i++)
        {
            context.Emit((int)EveEvent.DamageRequested, hits[i].Source, target, EntityId.None, hits[i].Amount,
                hits[i].Cause);
            requested += hits[i].Amount;
        }
        context.Emit((int)EveEvent.DamageAdjusted, EntityId.None, target, EntityId.None,
            requested * ship.DamageTakenMultiplier, reason: (int)EveReason.ModeDamageTaken);
        hits.Sort(first, end - first, sourceOrder);
        var vector = DamageVector.Zero;
        for (var i = first; i < end; i++)
            vector += DamageVector.From(hits[i].Amount, hits[i].Profile).Scale(ship.DamageTakenMultiplier);
        var before = api.Hitpoints(target, now);
        var after = LayeredDamage.Apply(before, ship.Shield.Resonances, ship.Armor.Resonances,
            ship.Hull.Resonances, vector);
        var row = rows.Read(target);
        // Frozen ShieldChanged: move the analytic anchor only if the shield value changed.
        var shieldChanged = after.Shield != before.Shield;
        rows.Write(target, row with
        {
            ShieldAnchor = shieldChanged ? after.Shield : row.ShieldAnchor,
            ShieldAnchorUs = shieldChanged ? now : row.ShieldAnchorUs,
            Armor = after.Armor, Hull = after.Hull,
        });
        var appliedHitpoints = 0d + (before.Shield - after.Shield) + (before.Armor - after.Armor)
            + (before.Hull - after.Hull);
        context.Emit((int)EveEvent.LayeredDamageResolved, EntityId.None, target, EntityId.None, appliedHitpoints);
        if (after.Hull == 0)
        {
            if (!definition.DestructionLifecycle) throw new EveCapabilityGapException("ship-destruction");
            context.Emit((int)EveEvent.ShipDestroyed, EntityId.None, target, EntityId.None, 0);
            Destruction.Notify(context, target);
        }
    }

    private sealed class TargetThenArrival(DamageBatchCounters work) : IComparer<Hit>
    {
        public int Compare(Hit a, Hit b)
        {
            work.Comparisons++;
            var order = a.Target.Index.CompareTo(b.Target.Index);
            return order != 0 ? order : a.Arrival.CompareTo(b.Arrival);
        }
    }

    /// <summary>Frozen source id, then decimal cause id, with stable arrival order for ties.</summary>
    private sealed class SourceThenCause(DamageBatchCounters work) : IComparer<Hit>
    {
        public int Compare(Hit a, Hit b)
        {
            work.Comparisons++;
            var order = a.Source.Index.CompareTo(b.Source.Index);
            if (order != 0) return order;
            order = EveSequence.OrdinalKey(a.Cause).CompareTo(EveSequence.OrdinalKey(b.Cause));
            return order != 0 ? order : a.Arrival.CompareTo(b.Arrival);
        }
    }
}
