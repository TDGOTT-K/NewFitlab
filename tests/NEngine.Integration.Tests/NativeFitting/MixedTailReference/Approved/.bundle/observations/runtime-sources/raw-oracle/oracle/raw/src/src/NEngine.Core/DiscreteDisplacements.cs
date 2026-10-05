namespace NEngine.Core;

// Derived, not independently persisted: authoritative family histories own eligibility and payment.
internal sealed record DisplacementOrigin(string Mechanism,string SourceId,string AbilityId,long ActivationSequence,long TimeUs,long EventSequence);
internal sealed record DiscreteDisplacement(DisplacementOrigin Origin,string EntityKind,string EntityId,Vec3 Before,Vec3 After,Vec3 Velocity);

/// <summary>Shared spatial consumers read actual completed outcomes, never infer permission from geometry.</summary>
internal static class DiscreteDisplacements
{
    public static IReadOnlyList<DiscreteDisplacement> FromJump(ShipMicroJumpPlan jump){
        if(jump.Status!="completed")return [];
        if(jump.EndedAtUs is not long time||jump.EndSequence is not long sequence||sequence<=jump.ActivationSequence
            ||jump.Before is null||jump.After is null||jump.RetainedVelocity is null)
            throw new EngineException("DISPLACEMENT_ORIGIN","Completed spatial outcome requires its actual event cursor and geometry.");
        var origin=new DisplacementOrigin(jump.Settings.Group is null?"ship_micro_jump":"group_micro_jump",jump.SourceId,jump.AbilityId,jump.ActivationSequence,time,sequence);
        var rows=new List<DiscreteDisplacement>{new(origin,"ship",jump.SourceId,jump.Before,jump.After,jump.RetainedVelocity)};
        foreach(var row in jump.GroupResult?.Receivers.Where(r=>r.Moved)??[]){
            if(row.After is null)throw new EngineException("DISPLACEMENT_ORIGIN","Moved recipient requires an actual destination.");
            rows.Add(new(origin,row.EntityKind,row.EntityId,row.Before,row.After,row.Velocity));
        }
        return rows.ToArray();
    }
    public static IEnumerable<DiscreteDisplacement> History(IEnumerable<ShipMicroJumpPlan> jumps)=>jumps
        .Where(j=>j.Status=="completed").OrderBy(j=>j.EndSequence).SelectMany(FromJump);

    public static IReadOnlyList<DiscreteDisplacement> FromTransport(TransportDoomsdayShot shot)=>shot.Status!="completed"?[]:shot.Receivers.Where(r=>r.Moved).Select(r=>new DiscreteDisplacement(
        new("transport_doomsday",shot.SourceId,shot.ModuleId,shot.ActivationSequence,shot.EndedAtUs!.Value,shot.EndSequence!.Value),r.EntityKind,r.EntityId,r.Before,r.After!,r.Velocity)).ToArray();
    public static IEnumerable<DiscreteDisplacement> History(WorldState world)=>History(world.ShipJumps).Concat(world.TransportDoomsdayShots.SelectMany(FromTransport)).OrderBy(d=>d.Origin.EventSequence);

    public static void Reanchor(ShipState ship,Vec3 destination,long timeUs){
        // Caller preserves its existing navigation cancellation order and cause.
        ship.Position=destination;
        if(ship.Motion is {} motion)ship.Motion=new(timeUs,destination,ship.Velocity,motion.DesiredVelocity,ResponseSeconds:motion.ResponseSeconds);
    }
    public static Vec3 BallisticPosition(Vec3 launch,Vec3 direction,double speed,long launchedAtUs,long timeUs,
        IEnumerable<DiscreteDisplacement> history,string entityKind,string entityId){
        var anchor=launch;var anchorUs=launchedAtUs;
        foreach(var row in history.Where(r=>r.EntityKind==entityKind&&r.EntityId==entityId&&r.Origin.TimeUs<=timeUs).OrderBy(r=>r.Origin.EventSequence)){
            anchor=row.After;anchorUs=row.Origin.TimeUs;
        }
        // Preserve the established multiplication order, including floating-point rounding.
        return anchor+direction*(speed*((timeUs-anchorUs)/1e6));
    }
}
