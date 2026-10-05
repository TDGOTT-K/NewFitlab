using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ProbeExperiment(string Policy,IReadOnlyList<Vec3> DeploymentOffsetsMeters);
public sealed record ProbeBinding(string ModuleId,EveProbeLifetimeInput Source,ProbeExperiment Experiment,int OpeningUnits);
public sealed record ProbeSpace(string OwnerId,string ModuleId,int TypeId,Vec3 Position,ProbeLife Life)
{
    public string? UnresolvedReason {get;set;}
}
public sealed record ProbeLauncherView(string EntityId,string ModuleId,string Policy,ScriptSupport Support,
    ScriptAvailability LaunchAvailability,int Loaded,int AvailableCargo,int ReservedForReload,long? ReloadDueAtUs,long ReadyAtUs,
    int OmittedProbes,IReadOnlyList<ProbeSpace> Probes)
{
    public string BatchRule=>"all_loaded_not_ammo_per_activation";
    public ScriptSupport ScanSupport=>ScriptSupport.unsupported;
    public ScriptNumber CapacitorCostGJ {get;init;}=ScriptNumber.Read(null,"NOT_PROJECTED");
}

public static class ProbeRuntime
{
    public const string Policy="native-probe-local-authored-offsets-reserved-return-space-experiment-v1";
    public static bool Contains(WorldState w,string ship,string? module)=>w.ProbeLaunchers.TryGetValue(ship,out var b)&&b.ModuleId==module;
    public static long Outstanding(WorldState w,string owner,string key)=>w.ProbeEntities.LongCount(p=>p.OwnerId==owner&&EveAmmoCargo.PoolKey(p.TypeId)==key&&p.Life.ReturnedAtUs is null);
    public static decimal ReservedVolume(WorldState w,string owner)=>w.ProbeLaunchers.TryGetValue(owner,out var b)
        ?Outstanding(w,owner,EveAmmoCargo.PoolKey(b.Source.ProbeTypeId))*(decimal)b.Source.Inputs["charge."+b.ModuleId+"/161"].Value:0;
    public static ProbeStock Stock(WorldState w,ShipState ship,AbilityState a){
        var b=w.ProbeLaunchers[ship.Id];var key=EveAmmoCargo.PoolKey(b.Source.ProbeTypeId);
        return new(ship.Id,a.Id,b.Source.Settings,b.OpeningUnits,a.Ammo,ship.AmmoCargo[key]+a.Reload.Reserved,w.TimeUs,w.EventSequence,a.ReadyAtUs,
            w.ProbeEntities.Where(p=>p.OwnerId==ship.Id).Select(p=>p.Life).ToArray());
    }
    public static string? Failure(WorldState w,ShipState ship,AbilityState a){
        if(!Contains(w,ship.Id,a.Id))return "PROBE_LAUNCHER_UNSUPPORTED";
        if(ship.Destroyed)return "SOURCE_DESTROYED";if(!DroneSystem.InSpace(ship))return "SOURCE_NOT_IN_SPACE";
        if(NativeJumpCloaking.Protected(ship,w.TimeUs))return "PROBE_JUMP_CLOAK_UNVERIFIED";
        if(NativeCloaking.ActionFailure(ship,w.TimeUs,CloakedAction.NonOffensiveModule) is {} cloak)return cloak;
        if(ModuleThermal.IsBurned(ship,a.Id))return "MODULE_BURNED_OUT";
        if(NaniteRepairSystem.Pending(w,ship.Id,a.Id))return "NANITE_MODULE_REPAIRING";
        return null;
    }
    public static void ValidateDefinition(WorldState w){
        if(w.ProbeLaunchers.Count>128||w.ProbeEntities.Count!=0)throw new EngineException("PROBE_DEFINITION","Initial probe entities must be empty and launcher roster bounded.");
        foreach(var (owner,b) in w.ProbeLaunchers){
            var ship=w.Ships.Single(s=>s.Id==owner);var a=ship.Abilities.Single(x=>x.Id==b.ModuleId);var key=EveAmmoCargo.PoolKey(b.Source.ProbeTypeId);
            if(ship.Drone is not null||ship.Fighter is not null||ship.Observatory is not null||b.Experiment.Policy!=Policy
                ||b.Experiment.DeploymentOffsetsMeters is null||b.Experiment.DeploymentOffsetsMeters.Count!=8||a.Mechanism!="probeLauncher"
                ||a.ReloadSettings?.CargoKey!=key||a.Reload.Reserve!=0||a.ReloadSettings.Automatic||b.OpeningUnits!=a.Ammo+ship.AmmoCargo[key]
                ||Wire.Hash(b.Source)!=Wire.Hash(EveProbeLifetime.Read(w.FittingGraphs[owner].Snapshot.Graph,b.ModuleId)))
                throw new EngineException("PROBE_DEFINITION","Explicit native source, bounded authored geometry and native payment and fixed shared magazine required.");
            foreach(var offset in b.Experiment.DeploymentOffsetsMeters){if(offset is null)throw new EngineException("PROBE_DEFINITION","Explicit finite birth offsets required.");WorldFactory.CheckVector(offset);}
            var proposed=ship with{AmmoCargo=new(ship.AmmoCargo)};proposed.AmmoCargo[key]+=a.Ammo;
            if(!ChargeSwitching.Fits(w,proposed))throw new EngineException("PROBE_RETURN_SPACE_REQUIRED","This experiment requires initial cargo capacity for all loaded probes to return.");
            ProbeLifecycle.Validate(Stock(w,ship,a));
        }
    }
    public static IReadOnlyList<ProbeLauncherView> Observe(WorldState w,string team)=>w.ProbeLaunchers.Where(p=>w.Ships.Single(s=>s.Id==p.Key).Team==team).Select(pair=>{
        var ship=w.Ships.Single(s=>s.Id==pair.Key);var a=ship.Abilities.Single(a=>a.Id==pair.Value.ModuleId);var rows=w.ProbeEntities.Where(p=>p.OwnerId==ship.Id).ToArray();
        var reason=Failure(w,ship,a)??(rows.Any(p=>p.UnresolvedReason is not null)?"PROBE_LIFECYCLE_UNRESOLVED":a.Reload.DueAtUs is not null?"RELOAD_IN_PROGRESS":a.ReadyAtUs>w.TimeUs?"PROBE_LAUNCH_COOLDOWN":a.Ammo==0?"PROBE_MAGAZINE_EMPTY":rows.Count(p=>p.Life.ReturnedAtUs is null)+a.Ammo>8?"PROBE_PARTIAL_LAUNCH_UNVERIFIED":ship.Capacitor<ship.Capabilities!.Abilities[a.Id].CapacitorCost?"CAPACITOR_INSUFFICIENT":null);
        var retained=rows.Where(p=>p.Life.ReturnedAtUs is null).Concat(rows.Where(p=>p.Life.ReturnedAtUs is not null).TakeLast(32)).OrderBy(p=>p.Life.LaunchSequence).ThenBy(p=>p.Life.Id,StringComparer.Ordinal).ToArray();
        return new ProbeLauncherView(ship.Id,a.Id,Policy,ScriptSupport.supported,new(reason is null?ScriptAvailabilityState.ready:ScriptAvailabilityState.blocked,reason??"READY"),a.Ammo,ship.AmmoCargo[a.ReloadSettings!.CargoKey!],a.Reload.Reserved,a.Reload.DueAtUs,a.ReadyAtUs,rows.Length-retained.Length,retained.Select(Wire.Clone).ToArray()){CapacitorCostGJ=ScriptNumber.Known(ship.Capabilities!.Abilities[a.Id].CapacitorCost)};
    }).ToArray();
}

public sealed partial class Simulation
{
    private string? ProbeCommand(ShipState ship,Intent command){
        var a=ship.Abilities.SingleOrDefault(a=>a.Id==command.AbilityId);
        if(a is null||!ProbeRuntime.Contains(World,ship.Id,a.Id))return "PROBE_LAUNCHER_UNSUPPORTED";
        if(EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null||command.EndAimPoint is not null)return "PROBE_COMMAND_PARAMETERS";
        if(ProbeRuntime.Failure(World,ship,a) is {} failure)return failure;
        if(World.ProbeEntities.Any(p=>p.OwnerId==ship.Id&&p.UnresolvedReason is not null))return "PROBE_LIFECYCLE_UNRESOLVED";
        if(command.Kind=="RecallProbes")return ReturnProbes(ship,a,command.TargetId,"manual",command.CommandId);
        if(command.TargetId is not null)return "PROBE_COMMAND_PARAMETERS";
        var b=World.ProbeLaunchers[ship.Id];if(ship.Capacitor<ship.Capabilities!.Abilities[a.Id].CapacitorCost)return "CAPACITOR_INSUFFICIENT";
        if(World.ProbeEntities.Count+a.Ammo>4096)return "PROBE_HISTORY_BUDGET";
        var positions=b.Experiment.DeploymentOffsetsMeters.Take(Math.Min(a.Ammo,8)).Select(v=>ship.Position+v).ToArray();
        foreach(var position in positions){try{WorldFactory.CheckVector(position);}catch(EngineException){return "PROBE_DEPLOYMENT_GEOMETRY";}}
        var ids=Enumerable.Range(0,Math.Min(a.Ammo,8)).Select(i=>"probe:"+(World.EventSequence+1)+":"+i).ToArray();
        var result=ProbeInventoryTransactions.Launch(World,ship,a,ProbeRuntime.Stock(World,ship,a),World.TimeUs,World.EventSequence+1,command.CommandId,ids);
        if(!result.Applied)return result.Failure;
        ResourceSystem.SpendCapacitor(ship,ship.Capabilities!.Abilities[a.Id].CapacitorCost,World.TimeUs);
        var born=result.Stock.History.TakeLast(ids.Length).Select((p,i)=>new ProbeSpace(ship.Id,a.Id,b.Source.ProbeTypeId,positions[i],p)).ToArray();World.ProbeEntities.AddRange(born);
        var ev=Emit(CombatEventKind.ProbeLaunched,ship.Id,entity:a.Id,cause:command.CommandId,reason:ProbeRuntime.Policy);Events[^1]=ev with{ProbeChanges=born.Select(Wire.Clone).ToArray()};return null;
    }
    private string? ReturnProbes(ShipState ship,AbilityState a,string? target,string reason,string? command){
        var selected=World.ProbeEntities.Where(p=>p.OwnerId==ship.Id&&p.Life.ReturnedAtUs is null&&(target is null||p.Life.Id==target)
            &&(reason!="expired"||p.Life.ExpiresAtUs==World.TimeUs)).ToArray();
        if(selected.Length==0)return "PROBE_NOT_DEPLOYED";
        var stock=ProbeRuntime.Stock(World,ship,a);
        var result=ProbeLifecycle.Return(stock,World.TimeUs,World.EventSequence+1,selected.Select(p=>p.Life.Id).ToArray(),reason,command,100000);
        if(!result.Applied)return result.Failure;
        // Return-space reservation is released in the same transaction as the cargo credit.
        // Current required space already includes every selected probe, so conversion cannot overfill.
        if(!ChargeSwitching.Fits(World,ship))throw new EngineException("PROBE_CARGO_INVARIANT","Reserved return space lost.");
        var key=a.ReloadSettings!.CargoKey!;ship.AmmoCargo[key]+=result.CargoCredited;
        foreach(var row in selected){var at=World.ProbeEntities.IndexOf(row);World.ProbeEntities[at]=row with{Life=result.Stock.History.Single(p=>p.Id==row.Life.Id)};}
        var ev=Emit(CombatEventKind.ProbeReturned,ship.Id,entity:a.Id,cause:command,reason:reason);Events[^1]=ev with{ProbeChanges=World.ProbeEntities.Where(p=>selected.Any(s=>s.Life.Id==p.Life.Id)).Select(Wire.Clone).ToArray()};return null;
    }
    private void ResolveProbes(){
        foreach(var (owner,b) in World.ProbeLaunchers){
            var ship=World.Ships.Single(s=>s.Id==owner);var a=ship.Abilities.Single(a=>a.Id==b.ModuleId);
            var live=World.ProbeEntities.Where(p=>p.OwnerId==owner&&p.Life.ReturnedAtUs is null&&p.UnresolvedReason is null).ToArray();if(live.Length==0)continue;
            if(ship.Destroyed){foreach(var p in live)p.UnresolvedReason="PROBE_OWNER_LOSS_RULE_UNKNOWN";
                var ev=Emit(CombatEventKind.ProbeUnresolved,owner,entity:a.Id,reason:"PROBE_OWNER_LOSS_RULE_UNKNOWN");Events[^1]=ev with{ProbeChanges=live.Select(Wire.Clone).ToArray()};continue;}
            if(live.Any(p=>p.Life.ExpiresAtUs==World.TimeUs)){var error=ReturnProbes(ship,a,null,"expired",null);if(error is not null)throw new EngineException(error,"Automatic probe expiry could not settle.");}
            // Arena transit is not a native system jump or docking operation. Probes stay
            // at their own positions; only their independent expiry is resolved here.
        }
    }
}
