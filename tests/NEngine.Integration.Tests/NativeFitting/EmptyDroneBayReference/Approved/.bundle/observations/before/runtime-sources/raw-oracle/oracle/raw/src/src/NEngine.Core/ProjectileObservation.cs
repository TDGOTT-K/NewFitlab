namespace NEngine.Core;

/// <summary>Current full-space synthetic sensors. Projection carries actionable projectile state, not checkpoint internals.</summary>
public static class ProjectileObservation
{
    public static IReadOnlyList<MissileContact> Describe(WorldState world)
    {
        var teams=world.Ships.ToDictionary(s=>s.Id,s=>s.Team,StringComparer.Ordinal);
        return world.Missiles.Where(m=>m.Status=="inFlight").OrderBy(m=>m.Id,StringComparer.Ordinal).Select(m=>
            new MissileContact(m.Id,m.SourceId,m.TargetId,teams[m.SourceId],m.Position,m.Speed,m.Hitpoints,m.ExpiresAtUs){TargetKind=m.TargetKind,ProjectileKind=m.Defender is not null?"defender":m.Breacher is not null?"breacherPod":"missile"}).ToArray();
    }
}
