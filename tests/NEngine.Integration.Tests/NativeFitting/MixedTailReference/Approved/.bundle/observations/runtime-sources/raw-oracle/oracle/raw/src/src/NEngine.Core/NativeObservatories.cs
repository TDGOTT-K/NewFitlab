using NEngine.Core.Dogma;
namespace NEngine.Core;

public sealed record ObservatoryCargo(string Id,string OwnerId,string LifetimePolicy,bool Omega);
public sealed record DeploymentObstacle(string Id,string Kind,Vec3 Position);
public sealed record ObservatoryEnvironment(string SpaceClass,bool Deadspace,List<DeploymentObstacle> Obstacles);
public sealed record ObservatoryExperiment(ObservatoryEnvironment Environment,List<ObservatoryCargo> Cargo)
{
    public string Policy { get; init; }=NativeObservatories.Policy;
}
public sealed record NativeObservatoryPlan(string OwnerId,EveObservatoryInput Input,ObservatoryEnvironment Environment,bool Omega,int AnchoringLevel);
public sealed record ObservatoryRuntime(NativeObservatoryPlan Plan)
{
    public string Status { get; set; }="inventory";
    public ObservatoryState? Life { get; set; }
    public Intent? DeploymentIntent { get; set; }
    public long? DeploymentSequence { get; set; }
    public Vec3? DeploymentPosition { get; set; }
    public long? EndSequence { get; set; }
}
public sealed record ObservatoryAttempt(string ShipId,string ModuleId,double Sample,CloakingState Before,CloakingState After,string Cause);
public sealed record ObservatoryDeploymentRecord(long Sequence,long TimeUs,string EntityId,Intent Intent,Vec3 Position);
public sealed record ObservatoryPulseRecord(long Sequence,ObservatoryPulse Pulse,List<ObservatoryAttempt> Attempts);
public static partial class NativeObservatories
{
    public const string Policy="native-single-system-observatory-point-deployment-v1";
    public static bool Present(ShipState s)=>s.Observatory is null||s.Observatory.Status is "deploying" or "active";
    public static void Environment(ObservatoryEnvironment e){
        if(e is null||e.SpaceClass is not("highsec" or "lowsec" or "nullsec" or "wormhole" or "pochven" or "abyssal")||e.Obstacles is null||e.Obstacles.Count>128
            ||e.Obstacles.Any(o=>o is null)||e.Obstacles.Select(o=>o.Id).Distinct().Count()!=e.Obstacles.Count)
            throw new EngineException("OBSERVATORY_ENVIRONMENT","Explicit single-system space class and bounded obstacle list required.");
        foreach(var o in e.Obstacles){Fitting.FittingCompiler.CheckId(o.Id);WorldFactory.CheckVector(o.Position);if(o.Kind is not("stargate" or "station" or "upwell" or "controlTower"))throw new EngineException("OBSERVATORY_OBSTACLE","Known deployment obstacle required.");}
    }
    public static string? Admission(WorldState w,ShipState owner,ShipState item){
        var r=item.Observatory!;var p=r.Plan;
        if(p.OwnerId!=owner.Id)return "OBSERVATORY_NOT_OWNED";
        if(r.Status!="inventory")return "OBSERVATORY_ALREADY_DEPLOYED";
        if(!p.Omega||p.AnchoringLevel<p.Input.AnchoringLevel)return "OBSERVATORY_SKILL";
        if(p.Environment.Deadspace||p.Environment.SpaceClass is not("lowsec" or "nullsec"))return "OBSERVATORY_SPACE";
        if(p.Environment.Obstacles.Any(o=>(o.Position-owner.Position).Length()<(o.Kind=="controlTower"?100000:1000000)))return "OBSERVATORY_OBSTACLE_DISTANCE";
        if(w.Ships.Any(s=>s.Id!=item.Id&&s.Observatory is not null&&DroneSystem.InSpace(s)&&(s.Position-owner.Position).Length()<10000))return "OBSERVATORY_SEPARATION";
        return null;
    }
    public static void Initialize(ShipDefinition definition,ShipState ship){
        if(definition.Observatory is not {} p)return;
        Environment(p.Environment);Observatories.Validate(p.Input.Settings);LayeredDamage.Validate(p.Input.Defense);
        if(p.Input.TypeId!=58904||p.Input.Source.RuleVersion!=EveObservatory.RuleVersion||ship.Defense is null||Wire.Hash(ship.Defense)!=Wire.Hash(p.Input.Defense)
            ||ship.SignatureRadiusMeters!=p.Input.SignatureRadiusMeters||ship.ShieldRecharge?.RechargeSeconds!=p.Input.ShieldRechargeSeconds
            ||ship.MaxSpeed!=0||ship.Capacitor!=0||ship.CapacitorRecharge is not null||ship.Abilities.Count!=0||ship.Fighter is not null||ship.Drone is not null
            ||definition.FittingGraph is not null||definition.JumpArrival is not null||definition.Modes.Count!=0||definition.PhysicalMotion is not null||definition.InertiaTimeRef is not null
            ||ship.Defense.Layers.Any(l=>l.Hitpoints!=l.Capacity)||p.AnchoringLevel is <0 or >5)
            throw new EngineException("OBSERVATORY_BODY","Stationary sourced passive observatory body required.");
        ship.Observatory=new(Wire.Clone(p));
    }
    public static double Sample(ulong seed,string id,int ordinal,string ship,string module)=>DeterministicRandom.EffectSample(seed,id,module,ordinal,Policy,ship);
    public static void ValidateDefinitions(WorldState world){
        if(world.Ships.Where(s=>s.Observatory is not null).Select(s=>Wire.Hash(s.Observatory!.Plan.Environment)).Distinct().Count()>1)
            throw new EngineException("OBSERVATORY_ENVIRONMENT","All observatories share one modeled system environment.");
        foreach(var item in world.Ships.Where(s=>s.Observatory is not null)){
            var owner=world.Ships.SingleOrDefault(s=>s.Id==item.Observatory!.Plan.OwnerId);
            if(owner is null||owner.Id==item.Id||owner.Team!=item.Team||owner.Observatory is not null||!world.FittingGraphs.ContainsKey(owner.Id)
                ||world.SpatialTrips.Any(t=>t.Plan.ShipId==item.Id))throw new EngineException("OBSERVATORY_OWNER","Passive inventory requires an existing fitted ship owner and cannot use authored travel.");
            var source=item.Observatory!.Plan.Input.Source;var native=world.FittingGraphs[owner.Id].Snapshot.Source;
            if(source.BuildNumber!=native.BuildNumber||source.ArchiveSha256!=native.ArchiveSha256||source.IndexSha256!=native.IndexSha256)
                throw new EngineException("OBSERVATORY_SOURCE","Observatory and owner must share their original dataset and index.");
        }
    }
}
