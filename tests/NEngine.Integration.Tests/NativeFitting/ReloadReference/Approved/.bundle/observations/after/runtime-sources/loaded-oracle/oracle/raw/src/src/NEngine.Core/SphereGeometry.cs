namespace NEngine.Core;

public sealed record SphereRangeResult(string Model,double CenterDistanceMeters,double SourceRadiusMeters,
    double TargetRadiusMeters,double EffectRadiusMeters,double SignedClearanceMeters,bool Intersects);

/// <summary>Geometric hypotheses only. A caller must independently establish the applicable game rule.</summary>
public static class SphereGeometry
{
    public const string RuleVersion="sphere-range-hypothesis-comparison-v1";
    public static IReadOnlyList<SphereRangeResult> Compare(Vec3 source,double sourceRadius,Vec3 target,double targetRadius,double effectRadius)
    {
        if(source is null||target is null)throw new EngineException("GEOMETRY_POSITION","Explicit centers required.");
        WorldFactory.CheckVector(source);WorldFactory.CheckVector(target);
        if(new[]{sourceRadius,targetRadius,effectRadius}.Any(r=>!double.IsFinite(r)||r<0||r>1e9))
            throw new EngineException("GEOMETRY_RADIUS","Finite radii in [0,1e9] required.");
        var distance=(target-source).Length();
        SphereRangeResult Model(string name,double sr,double tr){
            var clearance=distance-(sr+tr+effectRadius);
            return new(name,distance,sr,tr,effectRadius,clearance,clearance<=0);
        }
        return [Model("center_to_center",0,0),Model("center_to_target_surface",0,targetRadius),
            Model("source_surface_to_center",sourceRadius,0),Model("surface_to_surface",sourceRadius,targetRadius)];
    }
}
