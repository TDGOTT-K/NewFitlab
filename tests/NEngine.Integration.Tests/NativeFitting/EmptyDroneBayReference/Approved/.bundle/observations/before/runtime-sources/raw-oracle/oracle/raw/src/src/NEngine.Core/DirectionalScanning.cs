using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record DirectionalScanRequest(Vec3 Direction,double AngleDegrees,double RangeMeters);
public sealed record DirectionalScanContact(string EntityId,int TypeId);
public sealed record DirectionalScanRun(string Id,string EntityId,string CommandId,long SampledAtUs,long EventSequence,
    long ReadyAtUs,DirectionalScanRequest Request,Vec3 OriginMeters,double MaximumRangeMeters,IReadOnlyList<DirectionalScanContact> Contacts);
public sealed record DirectionalScanView(string EntityId,ScriptSupport Support,string ReasonCode,ScriptAvailability Availability,
    ScriptNumber MaximumRangeMeters,long? ReadyAtUs,int OmittedRuns,IReadOnlyList<DirectionalScanRun> Runs)
{
    public string Policy=>DirectionalScanning.Policy;
    public string ReceiverScope=>"native_ordinary_ships_only_no_position_distance_team_or_lock_permission";
}

/// <summary>Explicit native-ship cone snapshot. Does not modify ordinary sensors or grant targeting.</summary>
public static class DirectionalScanning
{
    public const string Policy="native-ship-directional-cone-snapshot-two-second-reset-experiment-v1";
    public const long CooldownUs=2_000_000;
    public static bool Native(WorldState w,ShipState s)=>s.Drone is null&&s.Fighter is null&&s.Observatory is null&&w.FittingGraphs.ContainsKey(s.Id);
    public static double Attribute(WorldState w,ShipState s,int id){
        var graph=NativeModeRuntime.Graph(w,s,w.FittingGraphs[s.Id]);
        if(!graph.Definitions.TryGetValue(id,out var d)||d.Name!=(id==5796?"maxDirectionalScanRange":"dscanImmune")||d.UnitId!=(id==5796?1:137))throw new EngineException("DIRECTIONAL_SCAN_SOURCE_UNKNOWN","Native definition and unit required; missing immunity is not zero.");
        CommandBursts.Overlay(graph,w.Effects.Where(e=>e.TargetId==s.Id&&e.Status=="active"&&e.CommandBurst is not null).ToArray());
        var value=new DogmaEvaluator(graph).Evaluate("ship",id).Value;
        if(!double.IsFinite(value)||(id==5796?(value<0||value>1e15):value is not (0 or 1)))throw new EngineException("DIRECTIONAL_SCAN_SOURCE_INVALID","Finite bounded native range and boolean native immunity required.");
        return value;
    }
    public static long? ReadyAt(WorldState w,string id)=>w.DirectionalScans.LastOrDefault(r=>r.EntityId==id)?.ReadyAtUs;
    public static string? Failure(WorldState w,ShipState s){
        if(w.DirectionalScanPolicy!=Policy)return "DIRECTIONAL_SCAN_NOT_ENABLED";
        if(!Native(w,s))return "DIRECTIONAL_SCAN_NATIVE_SHIP_REQUIRED";
        if(s.Destroyed)return "SOURCE_DESTROYED";if(!DroneSystem.InSpace(s))return "SOURCE_NOT_IN_SPACE";
        if(ReadyAt(w,s.Id) is long ready&&ready>w.TimeUs)return "DIRECTIONAL_SCAN_COOLDOWN";
        return null;
    }
    public static bool Inside(Vec3 delta,DirectionalScanRequest request){
        var distance=delta.Length();if(distance>request.RangeMeters)return false;
        if(distance==0||request.AngleDegrees==360)return true;
        var d=request.Direction;var dot=(delta.X*d.X+delta.Y*d.Y+delta.Z*d.Z)/(distance*d.Length());
        return Math.Acos(Math.Clamp(dot,-1,1))*180/Math.PI<=request.AngleDegrees/2;
    }
    public static void ValidateDefinition(WorldState w){
        if(w.DirectionalScanPolicy is null)return;
        if(w.DirectionalScanPolicy!=Policy)throw new EngineException("DIRECTIONAL_SCAN_POLICY","Explicit native ordinary ship directional scan policy required.");
        foreach(var s in w.Ships.Where(s=>Native(w,s))){_=Attribute(w,s,5796);_=Attribute(w,s,1958);}
    }
    public static void Validate(WorldState w,WorldState initial){
        if(w.DirectionalScanPolicy!=initial.DirectionalScanPolicy||w.DirectionalScans is null||w.DirectionalScans.Count>4096||w.DirectionalScanPolicy is null&&w.DirectionalScans.Count!=0)
            throw new EngineException("CHECKPOINT_DIRECTIONAL_SCAN","Scenario-bound policy and bounded complete scan history required; results are authenticated by full production replay.");
    }
    public static IReadOnlyList<DirectionalScanView> Observe(WorldState w,string team)=>w.DirectionalScanPolicy is null?[]:w.Ships.Where(s=>s.Team==team).Select(s=>{
        var failure=Failure(w,s);var runs=w.DirectionalScans.Where(r=>r.EntityId==s.Id).ToArray();var native=Native(w,s);
        return new DirectionalScanView(s.Id,native?ScriptSupport.supported:ScriptSupport.unsupported,failure??Policy,
            new(failure is null?ScriptAvailabilityState.ready:ScriptAvailabilityState.blocked,failure??"READY"),native?ScriptNumber.Known(Attribute(w,s,5796)):ScriptNumber.Read(null,"DIRECTIONAL_SCAN_NATIVE_SHIP_REQUIRED"),ReadyAt(w,s.Id),Math.Max(0,runs.Length-8),runs.TakeLast(8).Select(Wire.Clone).ToArray());
    }).ToArray();
}

public sealed partial class Simulation
{
    private string? ScanDirectional(ShipState ship,Intent command){
        var request=command.DirectionalScan;
        if(request is null||request.Direction is null||command.TargetId is not null||command.AbilityId is not null||command.AimPoint is not null||command.EndAimPoint is not null||EntityCommandPolicy.ExtraMovement(command))return "DIRECTIONAL_SCAN_ARGUMENTS";
        if(DirectionalScanning.Failure(World,ship) is {} failure)return failure;
        if(!double.IsFinite(request.RangeMeters)||request.RangeMeters<0||!new double[]{5,15,30,60,90,180,360}.Contains(request.AngleDegrees))return "DIRECTIONAL_SCAN_GEOMETRY";
        try{WorldFactory.CheckVector(request.Direction);}catch(EngineException){return "DIRECTIONAL_SCAN_GEOMETRY";}
        if(request.Direction.Length()==0&&request.AngleDegrees!=360)return "DIRECTIONAL_SCAN_DIRECTION_REQUIRED";
        var maximum=DirectionalScanning.Attribute(World,ship,5796);if(request.RangeMeters>maximum)return "DIRECTIONAL_SCAN_RANGE";
        if(World.DirectionalScans.Count>=4096)return "DIRECTIONAL_SCAN_HISTORY_BUDGET";
        var contacts=World.Ships.Where(s=>s.Id!=ship.Id&&DirectionalScanning.Native(World,s)&&DroneSystem.InSpace(s)
            &&!NativeCloaking.Hidden(s)&&!NativeJumpCloaking.Protected(s,World.TimeUs)&&DirectionalScanning.Attribute(World,s,1958)==0
            &&DirectionalScanning.Inside(s.Position-ship.Position,request)).OrderBy(s=>s.Id,StringComparer.Ordinal)
            .Select(s=>new DirectionalScanContact(s.Id,World.FittingGraphs[s.Id].Snapshot.Graph.Items.Single(i=>i.Id=="ship").TypeId)).ToArray();
        var run=new DirectionalScanRun("dscan:"+(World.EventSequence+1),ship.Id,command.CommandId,World.TimeUs,World.EventSequence+1,checked(World.TimeUs+DirectionalScanning.CooldownUs),Wire.Clone(request),ship.Position with{},maximum,contacts);
        World.DirectionalScans.Add(run);var ev=Emit(CombatEventKind.DirectionalScanCompleted,ship.Id,entity:run.Id,cause:command.CommandId,reason:DirectionalScanning.Policy);
        Events[^1]=ev with{DirectionalScan=Wire.Clone(run)};return null;
    }
}
