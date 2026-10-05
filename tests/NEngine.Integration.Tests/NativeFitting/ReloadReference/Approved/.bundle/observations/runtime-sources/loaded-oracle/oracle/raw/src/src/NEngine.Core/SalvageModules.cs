using System.Text.Json;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record SalvageModuleDefinition(string ModuleId,int TypeId,JsonElement Effect){public string Policy {get;init;}=SalvageModules.Policy;}
public sealed record SalvageModuleSample(long CycleUs,double RangeMeters,double CapacitorCostGJ,double AccessBonusPercent);
public sealed record SalvageModuleView(string EntityId,string ModuleId,SalvageModuleSample Parameters,int OmittedCycles,IReadOnlyList<ScriptCollectionCycle> Cycles){
    public string Policy {get;init;}=SalvageModules.Policy;
    public ScriptSupport Support=>ScriptSupport.supported;
    public ScriptAvailability CollectAvailability {get;init;}=new(ScriptAvailabilityState.unknown,"TARGET_NOT_EVALUATED");
}

public static class SalvageModules
{
    public const string Policy="native-salvager-single-paid-attempt-authored-wreck-whole-cargo-experiment-v1";
    public const string RepeatPolicy="native-salvager-repeat-failed-paid-attempt-authored-wreck-whole-cargo-experiment-v1";
    public static bool SupportsPolicy(string? policy)=>policy is Policy or RepeatPolicy;
    public static bool Contains(WorldState w,string ship,string? module)=>w.SalvageModules.GetValueOrDefault(ship)?.Any(m=>m.ModuleId==module)==true;
    public static SalvageModuleSample Sample(DogmaGraph graph,string module){
        var node=graph.Items.Single(n=>n.Id=="module."+module);var eval=new DogmaEvaluator(graph);
        double R(int id,int unit){var t=eval.Evaluate(node.Id,id);if(!node.Attributes.ContainsKey(id)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("SALVAGE_MODULE_ATTRIBUTE","Explicit finite source with native units required: "+t.Key);return t.Value;}
        var ms=R(73,101);var range=R(54,1);var cost=R(6,114);var access=R(902,121);
        if(ms is <1 or >3600000||range<=0||access>1000)throw new EngineException("SALVAGE_MODULE_ATTRIBUTE","Bounded native salvage parameters required.");
        return new(checked((long)Math.Round(ms*1000)),range,cost,access);
    }
    public static SalvageModuleSample Sample(WorldState w,ShipState s,string module){var graph=NativeModeRuntime.Graph(w,s,w.FittingGraphs[s.Id]);CommandBursts.Overlay(graph,w.Effects.Where(e=>e.TargetId==s.Id&&e.Status=="active"&&e.CommandBurst is not null).ToArray());return Sample(graph,module);}
    public static void ValidateEffect(JsonElement e){
        if(e.GetProperty("_key").GetInt32()!=2757||e.GetProperty("guid").GetString()!="effects.Salvaging"||e.GetProperty("effectCategoryID").GetInt32()!=2||e.GetProperty("durationAttributeID").GetInt32()!=73||e.GetProperty("rangeAttributeID").GetInt32()!=54||e.GetProperty("dischargeAttributeID").GetInt32()!=6||new[]{"isOffensive","isAssistance","isWarpSafe","rangeChance","electronicChance","propulsionChance","disallowAutoRepeat"}.Any(k=>e.GetProperty(k).GetBoolean()))throw new EngineException("SALVAGE_MODULE_EFFECT","Complete reviewed native salvaging metadata required.");
    }
    public static void Validate(WorldState w){
        foreach(var (id,modules) in w.SalvageModules){
            if(!w.FittingGraphs.TryGetValue(id,out var graph)||!w.CollectionHolds.ContainsKey(id)||w.CollectionEnvironment is null||modules is null||modules.Count is <1 or >8||modules.Select(m=>m.ModuleId).Distinct().Count()!=modules.Count)throw new EngineException("SALVAGE_MODULE_BINDING","Native ship, cargo, finite wrecks and unique module identities required.");
            var ship=w.Ships.Single(s=>s.Id==id);if(ship.Drone is not null||ship.Fighter is not null)throw new EngineException("SALVAGE_MODULE_BINDING","Ship equipment required.");
            foreach(var m in modules){var n=graph.Snapshot.Graph.Items.SingleOrDefault(n=>n.Id=="module."+m.ModuleId);if(!SupportsPolicy(m.Policy)||n is null||n.TypeId!=m.TypeId||n.GroupId!=1122||n.CategoryId!=7||!n.Online||!n.RequiredSkills.ContainsKey(25863)||n.OtherId is not null||w.MiningModules.GetValueOrDefault(id)?.Any(x=>x.ModuleId==m.ModuleId)==true)throw new EngineException("SALVAGE_MODULE_BINDING","Native salvager and skill source required.");ValidateEffect(m.Effect);_=Sample(graph.Snapshot.Graph,m.ModuleId);}
        }
    }
    public static string? Failure(WorldState w,ShipState s,string module,CollectionSiteState? site){
        if(!Contains(w,s.Id,module))return "SALVAGE_MODULE_UNSUPPORTED";
        if(s.Destroyed)return "SOURCE_DESTROYED";if(!DroneSystem.InSpace(s))return "SOURCE_NOT_IN_SPACE";
        if(NativeJumpCloaking.Protected(s,w.TimeUs))return "SALVAGE_JUMP_CLOAK_UNVERIFIED";
        if(NativeCloaking.ActionFailure(s,w.TimeUs,CloakedAction.NonOffensiveModule) is {} cloak)return cloak;
        if(ModuleThermal.IsBurned(s,module))return "MODULE_BURNED_OUT";if(NaniteRepairSystem.Pending(w,s.Id,module))return "NANITE_MODULE_REPAIRING";
        if(site is null||!SensorSystem.Detects(w,s.Team,site.Definition.Position))return "COLLECTION_TARGET_UNAVAILABLE";
        if(site.Definition.Kind!="wreck")return "COLLECTION_RESOURCE_KIND";
        if((site.Definition.Position-s.Position).Length()>Sample(w,s,module).RangeMeters)return "COLLECTION_RANGE";return null;
    }
    public static IReadOnlyList<SalvageModuleView> Observe(WorldState w,string team)=>w.SalvageModules.OrderBy(p=>p.Key,StringComparer.Ordinal).Where(p=>w.Ships.Single(s=>s.Id==p.Key).Team==team).SelectMany(p=>p.Value.OrderBy(m=>m.ModuleId,StringComparer.Ordinal).Select(m=>{
        var cycles=w.CollectionCycles.Where(c=>c.DroneId==p.Key&&c.ModuleId==m.ModuleId).ToArray();var ship=w.Ships.Single(s=>s.Id==p.Key);var sample=Sample(w,ship,m.ModuleId);var failure=Failure(w,ship,m.ModuleId,null);
        var reason=failure!="COLLECTION_TARGET_UNAVAILABLE"?failure:cycles.Any(c=>c.Status=="pending"||c.SalvageContinuation?.RenewalState=="pending")?"COLLECTION_BUSY":ship.Capacitor<sample.CapacitorCostGJ?"CAPACITOR_INSUFFICIENT":null;
        return new SalvageModuleView(p.Key,m.ModuleId,sample,Math.Max(0,cycles.Length-64),cycles.TakeLast(64).Select(ScriptCollection.Cycle).ToArray()){Policy=m.Policy,CollectAvailability=reason is null?new(ScriptAvailabilityState.unknown,"TARGET_NOT_EVALUATED"):new(ScriptAvailabilityState.blocked,reason)};
    })).ToArray();
}

public sealed partial class Simulation
{
    private string? CollectSalvageModule(ShipState ship,Intent command,CollectionCycle? previous=null){
        var module=command.AbilityId!;var site=World.CollectionSites.SingleOrDefault(s=>s.Definition.Id==command.TargetId);
        if(EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null)return "SALVAGE_MODULE_PARAMETERS";
        if(SalvageModules.Failure(World,ship,module,site) is {} failure)return failure;
        if(World.CollectionCycles.Any(c=>c.DroneId==ship.Id&&c.ModuleId==module&&(c.Status=="pending"||previous is null&&c.SalvageContinuation?.RenewalState=="pending")))return "COLLECTION_BUSY";
        if(World.CollectionCycles.Count>=50000)return "COLLECTION_HISTORY_BUDGET";
        var sample=SalvageModules.Sample(World,ship,module);if(ship.Capacitor<sample.CapacitorCostGJ)return "CAPACITOR_INSUFFICIENT";
        return BeginSalvage(ship,site!,command,sample.CycleUs,sample.RangeMeters,sample.AccessBonusPercent,module,sample.CapacitorCostGJ,previous);
    }
    private string? StopSalvageModule(ShipState ship,Intent command){
        if(EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null||command.TargetId is not null)return "SALVAGE_MODULE_PARAMETERS";
        var index=World.CollectionCycles.FindIndex(c=>c.DroneId==ship.Id&&c.ModuleId==command.AbilityId&&(c.Status=="pending"||c.SalvageContinuation?.RenewalState=="pending"));if(index<0)return "COLLECTION_NOT_RUNNING";
        if(World.CollectionCycles[index].Status=="completed"){
            World.CollectionCycles[index]=World.CollectionCycles[index] with{StopCommand=Wire.Clone(command)};
            FinishSalvageRenewal(index,"stopped","MANUAL_STOP_AT_BOUNDARY",null);return null;
        }
        EndCollection(index,"cancelled","MANUAL_STOP_NO_PARTIAL_SALVAGE",command);return null;
    }
}
