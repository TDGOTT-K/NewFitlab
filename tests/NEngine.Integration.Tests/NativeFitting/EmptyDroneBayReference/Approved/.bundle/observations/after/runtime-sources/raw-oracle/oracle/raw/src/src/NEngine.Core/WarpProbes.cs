using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record WarpProbeExperiment(string Policy);
public sealed record WarpProbeBinding(string Policy,EveWarpProbeInput Source);
public sealed record WarpProbeState(string Id,string OwnerId,string ModuleId,int TypeId,Vec3 Position,Vec3 LaunchPosition,double RadiusMeters,
    long LaunchedAtUs,long ExpiresAtUs,long LaunchSequence,long ActivationSequence,string CommandId,double PaidCapacitorGJ)
{
    public long? ExpiredSequence {get;set;}
    public LayeredDefense Defense {get;init;}=null!;
    public double SignatureRadiusMeters {get;init;}
    public long? DestroyedAtUs {get;init;}
    public long? DestroyedSequence {get;init;}
}
public sealed record WarpProbeLauncherView(string OwnerId,string ModuleId,string Policy,ScriptSupport Support,ScriptAvailability LaunchAvailability,
    int Loaded,int AvailableCargo,int ReservedForReload,long? ReloadDueAtUs,long ReadyAtUs,long CycleUs,long LifetimeUs,double RadiusMeters,
    ScriptNumber CapacitorCostGJ,int OmittedProbes,IReadOnlyList<WarpProbeState> Probes)
{
    public ScriptSupport DamageSupport {get;init;}
}

public static class WarpProbes
{
    public const string Policy="native-warp-probe-stationary-local-field-independent-expiry-nullsec-experiment-v1";
    public const string DestructiblePolicy="native-warp-probe-bomb-smartbomb-local-field-independent-expiry-nullsec-experiment-v2";
    public static bool KnownPolicy(string policy)=>policy is Policy or DestructiblePolicy;
    public static bool Ended(WarpProbeState p)=>p.ExpiredSequence is not null||p.DestroyedSequence is not null;
    public static bool Contains(WorldState w,string owner,string? module)=>w.WarpProbeLaunchers.TryGetValue(owner,out var b)&&b.Source.ModuleId==module;
    public static void ValidateDefinition(WorldState w){
        if(w.WarpProbeLaunchers.Count>128||w.WarpProbes.Count!=0)throw new EngineException("WARP_PROBE_DEFINITION","Bounded native launchers and no initial detached probes required.");
        foreach(var (id,b) in w.WarpProbeLaunchers){
            var ship=w.Ships.Single(s=>s.Id==id);var a=ship.Abilities.Single(x=>x.Id==b.Source.ModuleId);
            var native=w.FittingGraphs.GetValueOrDefault(id);var key=EveAmmoCargo.PoolKey(b.Source.ProbeTypeId);
            if(!KnownPolicy(b.Policy)||native is null||ship.Drone is not null||ship.Fighter is not null||ship.Observatory is not null
                ||a.Mechanism!="warpProbeLauncher"||a.AmmoPerActivation!=1||a.Active||a.ReloadSettings is not {} reload
                ||reload.Capacity!=b.Source.MagazineCapacity||reload.DurationUs!=b.Source.ReloadUs||reload.Automatic||reload.CargoKey!=key||a.Reload.Reserve!=0
                ||!ship.AmmoCargo.ContainsKey(key)||native.AmmoCargo?.Entries.SingleOrDefault(e=>e.PoolKey==key)?.UnitCubicMeters!=b.Source.ChargeVolumeM3
                ||Wire.Hash(b.Source)!=Wire.Hash(EveWarpProbe.Read(native.Snapshot.Graph,a.Id))
                ||ship.Capabilities!.Abilities[a.Id].CapacitorCost!=b.Source.CapacitorCostGJ||ship.Capabilities.Abilities[a.Id].CycleUs!=b.Source.CycleUs)
                throw new EngineException("WARP_PROBE_DEFINITION","Native fixed source, payment, clock and shared magazine binding required.");
        }
    }
    public static string? Failure(WorldState w,ShipState ship,AbilityState a){
        if(!Contains(w,ship.Id,a.Id))return "WARP_PROBE_LAUNCHER_UNSUPPORTED";
        return DeployedProbeLauncher.Failure(w,ship,a,w.WarpProbes.Count);
    }
    public static bool AliveAt(WarpProbeState p,long time,long sequence)=>p.LaunchedAtUs<=time&&time<p.ExpiresAtUs&&p.LaunchSequence<sequence
        &&!(p.DestroyedAtUs<=time&&p.DestroyedSequence<sequence);
    public static Vec3 PositionAt(WorldState w,WarpProbeState p,long time,long sequence)=>DiscreteDisplacements.BallisticPosition(
        p.LaunchPosition,Vec3.Zero,0,p.LaunchedAtUs,time,DiscreteDisplacements.History(w).Where(d=>d.Origin.EventSequence<sequence),"warpProbe",p.Id);
    public static IReadOnlyList<string> Covering(WorldState w,Vec3 point,long time,long sequence)=>w.WarpProbes
        .Where(p=>AliveAt(p,time,sequence)&&(PositionAt(w,p,time,sequence)-point).Length()<=p.RadiusMeters)
        .Select(p=>p.Id).Order(StringComparer.Ordinal).ToArray();
    public static IReadOnlyList<WarpProbeLauncherView> Observe(WorldState w,string team)=>w.WarpProbeLaunchers
        .Where(p=>w.Ships.Single(s=>s.Id==p.Key).Team==team).OrderBy(p=>p.Key,StringComparer.Ordinal).Select(pair=>{
            var ship=w.Ships.Single(s=>s.Id==pair.Key);var b=pair.Value;var a=ship.Abilities.Single(a=>a.Id==b.Source.ModuleId);
            var rows=w.WarpProbes.Where(p=>p.OwnerId==ship.Id).ToArray();var retained=rows.Where(p=>!Ended(p))
                .Concat(rows.Where(Ended).OrderBy(p=>p.DestroyedSequence??p.ExpiredSequence).TakeLast(32)).OrderBy(p=>p.LaunchSequence).Select(Wire.Clone).ToArray();
            var failure=Failure(w,ship,a);
            return new WarpProbeLauncherView(ship.Id,a.Id,b.Policy,ScriptSupport.supported,new(failure is null?ScriptAvailabilityState.ready:ScriptAvailabilityState.blocked,failure??"READY"),
                a.Ammo,ship.AmmoCargo[a.ReloadSettings!.CargoKey!],a.Reload.Reserved,a.Reload.DueAtUs,a.ReadyAtUs,ship.Capabilities!.Abilities[a.Id].CycleUs,b.Source.LifetimeUs,b.Source.RadiusMeters,
                ScriptNumber.Known(ship.Capabilities.Abilities[a.Id].CapacitorCost),rows.Length-retained.Length,retained){DamageSupport=b.Policy==DestructiblePolicy?ScriptSupport.supported:ScriptSupport.unsupported};
        }).ToArray();
}

public sealed partial class Simulation
{
    private string? PrepareWarpProbeLaunch(ShipState ship,Intent command,out Action? commit){
        commit=null;
        var a=ship.Abilities.SingleOrDefault(a=>a.Id==command.AbilityId);
        if(a is null||!WarpProbes.Contains(World,ship.Id,a.Id))return "WARP_PROBE_LAUNCHER_UNSUPPORTED";
        if(command.TargetId is not null||EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null||command.EndAimPoint is not null)return "WARP_PROBE_COMMAND_PARAMETERS";
        if(WarpProbes.Failure(World,ship,a) is {} failure)return failure;
        var input=World.WarpProbeLaunchers[ship.Id].Source;var stats=ship.Capabilities!.Abilities[a.Id];
        var expires=checked(World.TimeUs+input.LifetimeUs);var ready=checked(World.TimeUs+stats.CycleUs);
        // Admission above is atomic: all failure checks precede shared resource mutation.
        commit=()=>{
        var activation=CommitDeployedProbeLaunch(ship,a,stats.CapacitorCost,ready);
        var sequence=World.EventSequence+1;
        var probe=new WarpProbeState("warp-probe:"+sequence,ship.Id,a.Id,input.ProbeTypeId,ship.Position with{},ship.Position with{},input.RadiusMeters,World.TimeUs,expires,sequence,activation.Sequence,command.CommandId,stats.CapacitorCost){Defense=Wire.Clone(input.Defense),SignatureRadiusMeters=input.SignatureRadiusMeters};
        World.WarpProbes.Add(probe);var ev=Emit(CombatEventKind.InterdictionProbeLaunched,ship.Id,entity:a.Id,cause:command.CommandId,reason:World.WarpProbeLaunchers[ship.Id].Policy);
        Events[^1]=ev with{WarpProbe=Wire.Clone(probe)};};return null;
    }
    private void ExpireWarpProbes(){
        foreach(var probe in World.WarpProbes.Where(p=>!WarpProbes.Ended(p)&&p.ExpiresAtUs==World.TimeUs).OrderBy(p=>p.LaunchSequence)){
            probe.ExpiredSequence=World.EventSequence+1;
            var ev=Emit(CombatEventKind.InterdictionProbeExpired,probe.OwnerId,entity:probe.ModuleId,cause:probe.Id,reason:World.WarpProbeLaunchers[probe.OwnerId].Policy);
            Events[^1]=ev with{WarpProbe=Wire.Clone(probe)};
        }
    }
}
