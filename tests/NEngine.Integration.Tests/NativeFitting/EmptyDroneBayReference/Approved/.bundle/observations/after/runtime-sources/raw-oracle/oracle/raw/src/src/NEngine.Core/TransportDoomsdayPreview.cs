using NEngine.Core.Dogma;
using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<TransportExperimentalClass>))]
public enum TransportExperimentalClass { ordinaryShip, capitalShip, unknown }
public sealed record TransportReceiverSample(string EntityId,Vec3 PositionMeters,Vec3 VelocityMetersPerSecond,
    TransportExperimentalClass ExperimentalClass);
public sealed record TransportDoomsdayAim(string Policy,string SourceEntityId,long StartedAtUs,Vec3 SourcePositionMeters,
    Vec3 EntranceMeters,Vec3 ExitMeters,IReadOnlyList<TransportReceiverSample> Receivers);
public sealed record TransportGeometry(Vec3 SourcePositionMeters,Vec3 EntranceMeters,Vec3 ExitMeters,double MaximumRangeMeters,double SphereRadiusMeters);
public sealed record TransportPlan(long StartedAtUs,long WarningDurationUs,long ExperimentalResolveAtUs,TransportGeometry Geometry);
public sealed record TransportReceiverPreview(string EntityId,bool Inside,bool WouldTransport,string ReasonCode,
    Vec3 BeforeMeters,Vec3 VelocityMetersPerSecond,Vec3? ProposedAfterMeters,ScriptNumber PlannedWarpRestrictionDurationUs);
public sealed record TransportDoomsdayPreviewResult(string Policy,string SourceRule,string SourceFitHash,string ModuleId,int TypeId,
    ScriptNumber NativeTransportOffsetUs,TransportPlan Plan,IReadOnlyList<TransportReceiverPreview> Receivers)
{
    public bool NativeBattleSupported=>false;
    public bool NativeGeometryVerified=>false;
    public bool NativeReceiverRulesVerified=>false;
    public bool WorldChanged=>false;
    public string ReceiverScope=>"caller_authored_classification_and_snapshot_not_native_world_roster";
}

/// <summary>Pure explicit preparation; no world mutations, resource payment or native class inference.</summary>
public static class TransportDoomsdayPreview
{
    public const string Policy="transport-two-radial-points-inclusive-center-sphere-authored-class-offset-velocity-warning-end-experiment-v1";
    static ScriptNumber NA(string code)=>new(ScriptValueState.notApplicable,null,code);
    static void Vector(Vec3? v){if(v is null)throw new EngineException("TRANSPORT_VECTOR","Finite bounded vectors required.");WorldFactory.CheckVector(v);}
    public static TransportPlan Plan(long start,long warning,TransportGeometry geometry){
        if(geometry is null||!double.IsFinite(geometry.MaximumRangeMeters)||geometry.MaximumRangeMeters is <=0 or >1e9
            ||!double.IsFinite(geometry.SphereRadiusMeters)||geometry.SphereRadiusMeters is <=0 or >1e9)
            throw new EngineException("TRANSPORT_GEOMETRY","Positive bounded source range and sphere radius required.");
        Vector(geometry.SourcePositionMeters);Vector(geometry.EntranceMeters);Vector(geometry.ExitMeters);
        if((geometry.EntranceMeters-geometry.SourcePositionMeters).Length()>geometry.MaximumRangeMeters
            ||(geometry.ExitMeters-geometry.SourcePositionMeters).Length()>geometry.MaximumRangeMeters)
            throw new EngineException("TRANSPORT_POINT_RANGE","Both experiment points must be within source radial range.");
        if(geometry.EntranceMeters==geometry.ExitMeters)
            throw new EngineException("TRANSPORT_POINTS","Distinct experiment entrance and exit required.");
        if(start<0||warning is <=0 or >3_600_000_000)
            throw new EngineException("TRANSPORT_CLOCK","Nonnegative start and bounded positive warning required.");
        long due;try{due=checked(start+warning);}catch(OverflowException){throw new EngineException("TRANSPORT_CLOCK","Transport clock overflow.");}
        return new(start,warning,due,geometry with{SourcePositionMeters=geometry.SourcePositionMeters with{},EntranceMeters=geometry.EntranceMeters with{},ExitMeters=geometry.ExitMeters with{}});
    }
    public static IReadOnlyList<TransportReceiverPreview> Select(TransportPlan plan,string sourceEntityId,long describedCapitalDurationUs,IReadOnlyList<TransportReceiverSample> receivers){
        if(plan is null||Plan(plan.StartedAtUs,plan.WarningDurationUs,plan.Geometry)!=plan)
            throw new EngineException("TRANSPORT_PLAN","Retained geometry or experimental clock differs.");
        if(string.IsNullOrWhiteSpace(sourceEntityId)||describedCapitalDurationUs is <=0 or >3_600_000_000||receivers is null||receivers.Count>256
            ||receivers.Any(r=>r is null||string.IsNullOrWhiteSpace(r.EntityId)||!Enum.IsDefined(r.ExperimentalClass))
            ||receivers.Select(r=>r.EntityId).Distinct(StringComparer.Ordinal).Count()!=receivers.Count)
            throw new EngineException("TRANSPORT_RECEIVERS","Bounded unique opaque receiver IDs, declared classes and described duration required.");
        var g=plan.Geometry;var offset=g.ExitMeters-g.EntranceMeters;
        return receivers.OrderBy(r=>r.EntityId,StringComparer.Ordinal).Select(r=>{
            Vector(r.PositionMeters);Vector(r.VelocityMetersPerSecond);
            var inside=(r.PositionMeters-g.EntranceMeters).Length()<=g.SphereRadiusMeters;
            var reason=!inside?"OUT_OF_RANGE":r.EntityId==sourceEntityId?"SOURCE_RECEIVER_RULE_UNVERIFIED":r.ExperimentalClass switch{
                TransportExperimentalClass.ordinaryShip=>"EXPERIMENTAL_TRANSPORT_PLANNED",
                TransportExperimentalClass.capitalShip=>"CAPITAL_NOT_TRANSPORTED",
                _=>"RECEIVER_CLASS_UNKNOWN"};
            var after=r.PositionMeters+offset;
            if(reason=="EXPERIMENTAL_TRANSPORT_PLANNED"&&(Math.Abs(after.X)>1e9||Math.Abs(after.Y)>1e9||Math.Abs(after.Z)>1e9))reason="DESTINATION_OUT_OF_BOUNDS";
            var move=reason=="EXPERIMENTAL_TRANSPORT_PLANNED";
            var residual=!inside?NA("OUT_OF_RANGE"):reason=="CAPITAL_NOT_TRANSPORTED"?ScriptNumber.Known(describedCapitalDurationUs):
                new ScriptNumber(ScriptValueState.unknown,null,"NONCAPITAL_OR_SOURCE_RESIDUAL_RULE_UNVERIFIED_NOT_APPLIED");
            return new TransportReceiverPreview(r.EntityId,inside,move,reason,r.PositionMeters with{},r.VelocityMetersPerSecond with{},move?after:null,residual);
        }).ToArray();
    }
    public static TransportDoomsdayPreviewResult Preview(EveTransportDoomsdayInput input,TransportDoomsdayAim aim){
        if(input is null||input.Parameters is null||input.Family!="transport"||aim is null||aim.Policy!=Policy)
            throw new EngineException("TRANSPORT_POLICY","Explicit transport source and experimental preview policy required.");
        var p=input.Parameters;var plan=Plan(aim.StartedAtUs,p.WarningDurationUs,new(aim.SourcePositionMeters,aim.EntranceMeters,aim.ExitMeters,p.SourceRangeMeters,p.SourceSphereRadiusMeters));
        return new(Policy,input.RuleVersion,input.FitHash,input.ModuleId,input.TypeId,input.NativeTransportOffsetUs,plan,
            Select(plan,aim.SourceEntityId,input.DescribedCapitalWarpRestrictionDurationUs,aim.Receivers));
    }
}
