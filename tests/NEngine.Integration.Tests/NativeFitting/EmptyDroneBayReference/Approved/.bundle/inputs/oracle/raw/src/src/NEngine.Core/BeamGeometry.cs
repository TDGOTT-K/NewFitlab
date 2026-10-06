using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record BeamGeometryDefinition(string Family,Vec3 Origin,Vec3 AimPoint,Vec3? EndAimPoint,double LengthMeters,double? RadiusMeters)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public double? ExperimentalHalfAngleDegrees {get;init;}
}
public sealed record BeamPointSample(string Id,Vec3 PositionMeters);
public sealed record BeamPointIntersection(string Id,double AxialDistanceMeters,double RadialDistanceMeters,bool Inside);

/// <summary>Explicit center-point, flat-ended cylinder hypothesis; not native game certification.</summary>
public static class BeamGeometry
{
    public const string RuleVersion="anchored-flat-cylinder-shortest-arc-experiment-v1";
    static double Dot(Vec3 a,Vec3 b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;
    static Vec3 Unit(Vec3 v){var length=v.Length();if(!double.IsFinite(length)||length==0)throw new EngineException("BEAM_DIRECTION","A nonzero finite aiming direction is required.");return v*(1/length);}
    public static void ValidateTargets(IReadOnlyList<BeamPointSample> targets){
        if(targets is null||targets.Count>256||targets.Any(t=>t is null||string.IsNullOrWhiteSpace(t.Id)||t.PositionMeters is null)
            ||targets.Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()!=targets.Count)
            throw new EngineException("BEAM_TARGETS","At most 256 uniquely identified finite target centers required.");
        foreach(var target in targets)WorldFactory.CheckVector(target.PositionMeters);
    }
    public static void Validate(BeamGeometryDefinition g){
        if(g is {Family:"cone"}){
            if(g.RadiusMeters is not null||g.EndAimPoint is not null||g.ExperimentalHalfAngleDegrees is not double angle)
                throw new EngineException("CONE_GEOMETRY","Cone requires one aim point, explicit half angle and no cylinder radius.");
            _=ConeGeometry.Direction(new(g.Origin,g.AimPoint,g.LengthMeters,angle));return;
        }
        if(g is null||g.Origin is null||g.AimPoint is null||g.Family is not("lance" or "reaper" or "disruptive_lance")
            ||!double.IsFinite(g.LengthMeters)||g.RadiusMeters is null||!double.IsFinite(g.RadiusMeters.Value)||g.LengthMeters is <=0 or >1e9||g.RadiusMeters is <=0 or >1e9
            ||g.ExperimentalHalfAngleDegrees is not null||g.Family is "lance" or "disruptive_lance"&&g.EndAimPoint is not null||g.Family=="reaper"&&g.EndAimPoint is null)
            throw new EngineException("BEAM_GEOMETRY","Explicit family, positive bounded dimensions and one lance or two reaper aim points required.");
        WorldFactory.CheckVector(g.Origin);WorldFactory.CheckVector(g.AimPoint);
        var start=Unit(g.AimPoint-g.Origin);
        if(g.EndAimPoint is {} point){WorldFactory.CheckVector(point);var end=Unit(point-g.Origin);
            if(Dot(start,end)<=-1+1e-12)throw new EngineException("BEAM_SWEEP_AMBIGUOUS","Opposite or numerically near-opposite directions require an explicit sweep plane; this policy does not invent one.");}
    }
    public static Vec3 Direction(BeamGeometryDefinition g,double fraction){
        Validate(g);if(!double.IsFinite(fraction)||fraction is <0 or >1)throw new EngineException("BEAM_SWEEP_TIME","Sweep fraction must be in [0,1].");
        var start=Unit(g.AimPoint-g.Origin);if(g.EndAimPoint is null||fraction==0)return start;
        var end=Unit(g.EndAimPoint-g.Origin);if(fraction==1)return end;
        var dot=Math.Clamp(Dot(start,end),-1,1);var orthogonal=end-start*dot;var sine=orthogonal.Length();
        if(sine<1e-12)return Unit(start*(1-fraction)+end*fraction);
        var angle=Math.Atan2(sine,dot)*fraction;
        return Unit(start*Math.Cos(angle)+orthogonal*(Math.Sin(angle)/sine));
    }
    public static BeamPointIntersection Intersect(BeamGeometryDefinition g,double fraction,BeamPointSample target){
        if(target is null||string.IsNullOrWhiteSpace(target.Id)||target.PositionMeters is null)throw new EngineException("BEAM_TARGET","Identified finite target center required.");
        WorldFactory.CheckVector(target.PositionMeters);var direction=Direction(g,fraction);var delta=target.PositionMeters-g.Origin;
        if(g.Family=="cone"){
            var sample=ConeGeometry.Intersect(new(g.Origin,g.AimPoint,g.LengthMeters,g.ExperimentalHalfAngleDegrees!.Value),target);
            return new(target.Id,sample.AxialDistanceMeters,sample.RadialDistanceMeters,sample.Inside);
        }
        var axial=Dot(delta,direction);var radial=(delta-direction*axial).Length();
        return new(target.Id,axial,radial,axial>=0&&axial<=g.LengthMeters&&radial<=g.RadiusMeters);
    }
}
