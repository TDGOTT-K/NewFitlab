using NEngine.Core.Dogma;
using System.Globalization;

namespace NEngine.Core;

public sealed record StasisProbeExperiment(string Policy);
public sealed record StasisProbeBinding(string Policy,EveStasisProbeInput Source);
public sealed record StasisProbeState(string Id,string OwnerId,string ModuleId,int TypeId,Vec3 Position,long LaunchedAtUs,long DetonateAtUs,
    long LaunchSequence,long ActivationSequence,long ActivationOrdinal,string CommandId,double PaidCapacitorGJ)
{
    public long? DetonationSequence {get;set;}
    public Vec3 LaunchPosition {get;init;}=null!;
    public LayeredDefense Defense {get;init;}=null!;
    public double SignatureRadiusMeters {get;init;}
    public long? DestroyedAtUs {get;init;}
    public long? DestroyedSequence {get;init;}
}
public sealed record StasisProbeEffectOrigin(string ProbeId,long DetonationSequence);
public sealed record StasisProbeLauncherView(string OwnerId,string ModuleId,string Policy,ScriptSupport Support,ScriptAvailability LaunchAvailability,
    int Loaded,int AvailableCargo,int ReservedForReload,long? ReloadDueAtUs,long ReadyAtUs,long CycleUs,long WarningUs,long EffectDurationUs,double RadiusMeters,
    double SpeedPercent,ScriptNumber CapacitorCostGJ,int OmittedProbes,IReadOnlyList<StasisProbeState> Probes)
{
    public ScriptSupport DamageSupport {get;init;}=ScriptSupport.unsupported;
    public ScriptSupport MovementSupport {get;init;}=ScriptSupport.unsupported;
}

public static class StasisProbes
{
    public const string Policy="native-stasis-probe-fixed-position-detonation-web-refresh-local-experiment-v1";
    public const string PhysicalPolicy="native-stasis-probe-damage-serial-displacement-before-detonation-local-experiment-v2";
    public static bool KnownPolicy(string policy)=>policy is Policy or PhysicalPolicy;
    public static bool Ended(StasisProbeState p)=>p.DetonationSequence is not null||p.DestroyedSequence is not null;
    public static bool AliveAt(StasisProbeState p,long time,long sequence)=>p.LaunchedAtUs<=time&&time<=p.DetonateAtUs&&p.LaunchSequence<sequence
        &&!(p.DestroyedAtUs<=time&&p.DestroyedSequence<sequence)&&!(p.DetonateAtUs<=time&&p.DetonationSequence<sequence);
    public static Vec3 PositionAt(WorldState world,StasisProbeState p,long time,long sequence)=>DiscreteDisplacements.BallisticPosition(p.LaunchPosition,Vec3.Zero,0,p.LaunchedAtUs,time,
        DiscreteDisplacements.History(world).Where(d=>d.Origin.EventSequence<sequence),"stasisProbe",p.Id);
    public const string Rule="stasis-probe-web";
    public static bool Contains(WorldState world,string owner,string? module)=>world.StasisProbeLaunchers.TryGetValue(owner,out var b)&&b.Source.ModuleId==module;
    public static EffectPayload? Payload(WorldState world,string owner)=>world.StasisProbeLaunchers.TryGetValue(owner,out var b)
        ?new(Rule,EffectChannel.MaxSpeed,b.Source.DurationUs,1,b.Source.SpeedPercent,"webifier",false):null;
    public static void ValidateDefinition(WorldState world){
        if(world.StasisProbeLaunchers.Count>128||world.StasisProbes.Count!=0)throw new EngineException("STASIS_PROBE_DEFINITION","Bounded native launchers with no initial entities required.");
        foreach(var (id,b) in world.StasisProbeLaunchers){
            var ship=world.Ships.Single(s=>s.Id==id);var a=ship.Abilities.Single(a=>a.Id==b.Source.ModuleId);var native=world.FittingGraphs.GetValueOrDefault(id);var key=EveAmmoCargo.PoolKey(b.Source.ProbeTypeId);
            if(!KnownPolicy(b.Policy)||native is null||ship.Drone is not null||ship.Fighter is not null||ship.Observatory is not null||world.WarpProbeLaunchers.ContainsKey(id)
                ||a.Mechanism!="stasisProbeLauncher"||a.AmmoPerActivation!=1||a.Active||a.ReloadSettings is not {} reload||reload.Capacity!=b.Source.MagazineCapacity
                ||reload.DurationUs!=b.Source.ReloadUs||reload.Automatic||reload.CargoKey!=key||a.Reload.Reserve!=0||!ship.AmmoCargo.ContainsKey(key)
                ||native.AmmoCargo?.Entries.SingleOrDefault(e=>e.PoolKey==key)?.UnitCubicMeters!=b.Source.ChargeVolumeM3
                ||Wire.Hash(b.Source)!=Wire.Hash(EveStasisProbe.Read(native.Snapshot.Graph,a.Id))||ship.Capabilities!.Abilities[a.Id].CapacitorCost!=b.Source.CapacitorCostGJ||ship.Capabilities.Abilities[a.Id].CycleUs!=b.Source.CycleUs)
                throw new EngineException("STASIS_PROBE_DEFINITION","Native source, shared inventory and source-bound clocks required.");
        }
    }
    public static string? Failure(WorldState world,ShipState ship,AbilityState ability)=>!Contains(world,ship.Id,ability.Id)?"STASIS_PROBE_LAUNCHER_UNSUPPORTED":
        DeployedProbeLauncher.Failure(world,ship,ability,world.StasisProbes.Count,"STASIS_PROBE");
    public static IReadOnlyList<StasisProbeLauncherView> Observe(WorldState world,string team)=>world.StasisProbeLaunchers
        .Where(p=>world.Ships.Single(s=>s.Id==p.Key).Team==team).OrderBy(p=>p.Key,StringComparer.Ordinal).Select(pair=>{
            var ship=world.Ships.Single(s=>s.Id==pair.Key);var b=pair.Value;var a=ship.Abilities.Single(a=>a.Id==b.Source.ModuleId);var all=world.StasisProbes.Where(p=>p.OwnerId==ship.Id).ToArray();
            var rows=all.Where(p=>!Ended(p)).Concat(all.Where(Ended).OrderBy(p=>p.DestroyedSequence??p.DetonationSequence).TakeLast(32)).OrderBy(p=>p.LaunchSequence).Select(Wire.Clone).ToArray();
            var failure=Failure(world,ship,a);return new StasisProbeLauncherView(ship.Id,a.Id,b.Policy,ScriptSupport.supported,new(failure is null?ScriptAvailabilityState.ready:ScriptAvailabilityState.blocked,failure??"READY"),
                a.Ammo,ship.AmmoCargo[a.ReloadSettings!.CargoKey!],a.Reload.Reserved,a.Reload.DueAtUs,a.ReadyAtUs,ship.Capabilities!.Abilities[a.Id].CycleUs,b.Source.WarningUs,b.Source.DurationUs,b.Source.RadiusMeters,b.Source.SpeedPercent,
                ScriptNumber.Known(ship.Capabilities.Abilities[a.Id].CapacitorCost),all.Length-rows.Length,rows){DamageSupport=b.Policy==PhysicalPolicy?ScriptSupport.supported:ScriptSupport.unsupported,MovementSupport=b.Policy==PhysicalPolicy?ScriptSupport.supported:ScriptSupport.unsupported};
        }).ToArray();
    public static void ValidateEffect(WorldState world,EffectState effect,EffectPayload payload){
        var origin=effect.StasisProbe!;var p=world.StasisProbes.SingleOrDefault(p=>p.Id==origin.ProbeId);
        if(p is null||p.DestroyedSequence is not null||p.DetonationSequence!=origin.DetonationSequence||effect.SourceId!=p.OwnerId||effect.AbilityId!=p.ModuleId||effect.CauseId!=p.ActivationSequence.ToString(CultureInfo.InvariantCulture)
            ||effect.StartedAtUs!=p.DetonateAtUs||effect.StartEventSequence<=origin.DetonationSequence||effect.ActivationOrdinal!=p.ActivationOrdinal
            ||effect.ExpiresAtUs-effect.StartedAtUs!=payload.DurationUs||effect.Id!=CommandBursts.EffectId(effect.CauseId,payload.RuleId,effect.TargetId,true)
            ||effect.RuleId!=Rule||effect.Channel!=EffectChannel.MaxSpeed||effect.StackingGroup!=payload.StackingGroup||effect.MaintainRange||effect.CommandBurst is not null
            ||effect.Propulsion is not null||effect.PulsedReceiver is not null||effect.Range!=world.StasisProbeLaunchers[p.OwnerId].Source.RadiusMeters
            ||effect.EndReason is not (null or "TARGET_UNAVAILABLE" or "EXPIRED" or "REFRESHED"))throw new EngineException("CHECKPOINT_STASIS_EFFECT","Source-bound detached stasis effect required.");
        // Mandatory complete replay additionally proves eligibility, sampled receiver, strength, refresh and all event/state fields.
    }
}

public sealed partial class Simulation
{
    private string? PrepareStasisProbeLaunch(ShipState ship,Intent command,out Action? commit){
        commit=null;
        var a=ship.Abilities.SingleOrDefault(a=>a.Id==command.AbilityId);if(a is null||!StasisProbes.Contains(World,ship.Id,a.Id))return "STASIS_PROBE_LAUNCHER_UNSUPPORTED";
        if(command.TargetId is not null||EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null||command.EndAimPoint is not null)return "STASIS_PROBE_COMMAND_PARAMETERS";
        if(StasisProbes.Failure(World,ship,a) is {} failure)return failure;
        var input=World.StasisProbeLaunchers[ship.Id].Source;var stats=ship.Capabilities!.Abilities[a.Id];var detonate=checked(World.TimeUs+input.WarningUs);var ready=checked(World.TimeUs+stats.CycleUs);
        commit=()=>{
        var activation=CommitDeployedProbeLaunch(ship,a,stats.CapacitorCost,ready);
        var sequence=World.EventSequence+1;var probe=new StasisProbeState("stasis-probe:"+sequence,ship.Id,a.Id,input.ProbeTypeId,ship.Position with{},World.TimeUs,detonate,sequence,activation.Sequence,a.Activations,command.CommandId,stats.CapacitorCost){LaunchPosition=ship.Position with{},Defense=Wire.Clone(input.Defense),SignatureRadiusMeters=input.SignatureRadiusMeters};
        World.StasisProbes.Add(probe);var ev=Emit(CombatEventKind.StasisProbeLaunched,ship.Id,entity:a.Id,cause:command.CommandId,reason:World.StasisProbeLaunchers[ship.Id].Policy);Events[^1]=ev with{StasisProbe=Wire.Clone(probe)};};return null;
    }
    private bool ResolveStasisProbes(bool late=false){
        var resolved=false;
        foreach(var p in World.StasisProbes.Where(p=>!StasisProbes.Ended(p)&&p.DetonateAtUs==World.TimeUs&&(World.StasisProbeLaunchers[p.OwnerId].Policy==StasisProbes.PhysicalPolicy)==late).OrderBy(p=>p.LaunchSequence)){
            resolved=true;p.DetonationSequence=World.EventSequence+1;var ev=Emit(CombatEventKind.StasisProbeDetonated,p.OwnerId,entity:p.Id,cause:p.ActivationSequence.ToString(CultureInfo.InvariantCulture),reason:World.StasisProbeLaunchers[p.OwnerId].Policy);Events[^1]=ev with{StasisProbe=Wire.Clone(p)};
            var payload=StasisProbes.Payload(World,p.OwnerId)!;var radius=World.StasisProbeLaunchers[p.OwnerId].Source.RadiusMeters;
            var targets=World.Ships.Where(s=>s.Drone is null&&s.Fighter is null&&s.Observatory is null&&DroneSystem.InSpace(s)&&!NativeCloaking.Hidden(s)&&!NativeJumpCloaking.Protected(s,World.TimeUs)
                &&(s.Position-p.Position).Length()<=radius).OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();
            ApplyEffectRequests(targets.Select(s=>new EffectRequest(p.OwnerId,p.ModuleId,s.Id,p.ActivationSequence.ToString(CultureInfo.InvariantCulture),p.ActivationOrdinal,radius,payload){StasisProbe=new(p.Id,p.DetonationSequence.Value)}));
        }
        return resolved;
    }
}
