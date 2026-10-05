namespace NEngine.Core;

public sealed record WarpInterceptionResult(string Policy,string Outcome,Vec3 RequestedPosition,Vec3 ArrivalPosition,
    double RequestedDistanceMeters,double TravelDistanceMeters,string? FieldKind,string? FieldId,string? UnavailableReason);

/// <summary>Departure-frozen local ray/sphere interception; never a remote arena projection.</summary>
public static class WarpInterception
{
    public const string Policy="local-warp-catch-drag-departure-snapshot-first-edge-actual-distance-payment-experiment-v1";
    public const double DestinationWindowMeters=500000;
    internal sealed record Sphere(string Kind,string Id,Vec3 Center,double Radius);
    internal static IEnumerable<Sphere> Spheres(WorldState world,long time,long sequence){
        foreach(var f in world.InterdictionFields.Where(f=>Interdiction.Exists(f,time,sequence)))yield return new("field",f.Plan.Id,f.Plan.Center,f.Plan.RadiusMeters);
        foreach(var t in world.InterdictionEmitters){
            var e=world.Effects.Single(e=>e.Id==t.EffectId);
            if(InterdictionEmitters.Exists(e,time,sequence))yield return new("emitter",t.EffectId,InterdictionEmitters.Position(t,time,sequence),e.Emitter!.RadiusMeters);
        }
        foreach(var p in world.WarpProbes.Where(p=>WarpProbes.AliveAt(p,time,sequence)))yield return new("warpProbe",p.Id,WarpProbes.PositionAt(world,p,time,sequence),p.RadiusMeters);
        foreach(var p in world.BurstProjectorShots.Where(p=>world.FittingGraphs[p.SourceId].BurstProjectors[p.AbilityId].EffectId==6482&&NativeBurstProjector.Exists(p,time,sequence)))yield return new("burstProjector",p.Id,p.Center,p.Parameters.RadiusMeters);
    }
    public static WarpInterceptionResult Sample(WorldState world,WarpDestination route,Vec3 departure,long time,long sequence,bool immune){
        var distance=(route.ArrivalPosition-departure).Length();
        var result=new WarpInterceptionResult(Policy,immune?"immune":"clear",route.ArrivalPosition,route.ArrivalPosition,distance,distance,null,null,null);
        if(immune||distance==0)return result;
        var direction=(route.ArrivalPosition-departure)*(1/distance);
        var hits=new List<(Sphere Field,double Edge)>();
        foreach(var f in Spheres(world,time,sequence)){
            var delta=f.Center-departure;
            var along=delta.X*direction.X+delta.Y*direction.Y+delta.Z*direction.Z;
            var perpendicular=delta-direction*along;
            var squared=perpendicular.X*perpendicular.X+perpendicular.Y*perpendicular.Y+perpendicular.Z*perpendicular.Z;
            if(squared>f.Radius*f.Radius)continue;
            var half=Math.Sqrt(Math.Max(0,f.Radius*f.Radius-squared));var entry=along-half;var exit=along+half;
            // Origin-covering fields remain the existing departure gate, not an arrival override.
            if(entry<=0||exit<distance-DestinationWindowMeters||entry>distance+DestinationWindowMeters)continue;
            hits.Add((f,entry));
        }
        // Multi-field priority is explicitly experimental: first ray entry, then domain/id.
        var ordered=hits.OrderBy(h=>h.Edge).ThenBy(h=>h.Field.Kind,StringComparer.Ordinal).ThenBy(h=>h.Field.Id,StringComparer.Ordinal).ToArray();
        if(ordered.Length==0)return result;
        var chosen=ordered[0];var arrival=departure+direction*chosen.Edge;
        var reason=chosen.Edge<150000?"WARP_INTERCEPTION_BELOW_TIMING_DOMAIN":Math.Abs(arrival.X)>1e9||Math.Abs(arrival.Y)>1e9||Math.Abs(arrival.Z)>1e9?"WARP_INTERCEPTION_OUT_OF_BOUNDS":null;
        return result with{Outcome=reason is null?chosen.Edge<=distance?"caught":"dragged":"unexecutable",ArrivalPosition=arrival,TravelDistanceMeters=(arrival-departure).Length(),FieldKind=chosen.Field.Kind,FieldId=chosen.Field.Id,UnavailableReason=reason};
    }
}
