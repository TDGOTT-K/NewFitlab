namespace NEngine.Core;

public sealed record ConeGeometryDefinition(Vec3 Origin,Vec3 AimPoint,double RangeMeters,double HalfAngleDegrees);
public sealed record ConePointIntersection(string Id,double DistanceMeters,double AxialDistanceMeters,double RadialDistanceMeters,bool Inside);

/// <summary>Explicit experimental spherical sector over target centers; no native cone angle is inferred.</summary>
public static class ConeGeometry
{
    public const string RuleVersion="anchored-spherical-sector-centers-experiment-v1";
    static double Dot(Vec3 a,Vec3 b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;
    public static Vec3 Direction(ConeGeometryDefinition g){
        if(g is null||g.Origin is null||g.AimPoint is null||!double.IsFinite(g.RangeMeters)||g.RangeMeters is <=0 or >1e9
            ||!double.IsFinite(g.HalfAngleDegrees)||g.HalfAngleDegrees is <=0 or >=90)
            throw new EngineException("CONE_GEOMETRY","Explicit positive bounded range and experimental half angle strictly between 0 and 90 degrees required.");
        WorldFactory.CheckVector(g.Origin);WorldFactory.CheckVector(g.AimPoint);
        var delta=g.AimPoint-g.Origin;var length=delta.Length();
        if(!double.IsFinite(length)||length==0)throw new EngineException("CONE_DIRECTION","Nonzero finite aiming direction required.");
        return delta*(1/length);
    }
    public static ConePointIntersection Intersect(ConeGeometryDefinition g,BeamPointSample target){
        var direction=Direction(g);
        if(target is null||string.IsNullOrWhiteSpace(target.Id)||target.PositionMeters is null)
            throw new EngineException("CONE_TARGET","Identified finite target center required.");
        WorldFactory.CheckVector(target.PositionMeters);
        var delta=target.PositionMeters-g.Origin;var distance=delta.Length();var axial=Dot(delta,direction);
        var radial=(delta-direction*axial).Length();
        // atan2 keeps lateral clearance at large axial distances; no subtracting nearly equal squares.
        var inside=distance<=g.RangeMeters&&axial>=0&&Math.Atan2(radial,axial)<=g.HalfAngleDegrees*(Math.PI/180);
        return new(target.Id,distance,axial,radial,inside);
    }
}
