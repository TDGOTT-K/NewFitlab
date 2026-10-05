using System.Text.Json;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record MiningModuleDefinition(string ModuleId,int TypeId,string Role,JsonElement Effect)
{
    public string Policy {get;init;}=MiningModules.Policy;
    public MiningCrystalBinding? Crystal {get;init;}
}
public sealed record MiningModuleSample(long CycleUs,double RangeMeters,decimal YieldCubicMeters,decimal WasteMultiplier,double WasteProbability,double CapacitorCostGJ)
{
    public MiningCriticalParameters? Critical {get;init;}
}
public sealed record MiningModuleView(string EntityId,string ModuleId,string Role,string Policy,MiningModuleSample Parameters,int OmittedCycles,IReadOnlyList<CollectionCycle> Cycles)
{
    public string? DestinationResourceHoldId {get;init;}
    public MiningCrystalView? Crystal {get;init;}
}

/// <summary>Native module adapter; extraction arithmetic is shared with drones.</summary>
public static class MiningModules
{
    public const string Policy="native-cold-miner-single-paid-cycle-ordinary-cargo-floor-yield-first-waste-experiment-v1";
    public static string Role(DogmaItem node)=>node.RequiredSkills.ContainsKey(25544)&&node.GroupId is 737 or 4138?"gas":node.RequiredSkills.ContainsKey(16281)?"ice":node.RequiredSkills.ContainsKey(3386)?"ore":throw new EngineException("MINING_MODULE_ROLE","A sourced mining, ice or eligible gas harvesting skill is required.");
    public static void ValidateEffect(JsonElement e){
        var id=e.GetProperty("_key").GetInt32();
        if(id is not(67 or 2726)||e.GetProperty("guid").GetString()!=(id==67?"effects.Laser":"effects.CloudMining")||e.GetProperty("effectCategoryID").GetInt32()!=2
            ||e.GetProperty("durationAttributeID").GetInt32()!=73||e.GetProperty("rangeAttributeID").GetInt32()!=54||e.GetProperty("dischargeAttributeID").GetInt32()!=6
            ||new[]{"isOffensive","isAssistance","isWarpSafe","rangeChance","electronicChance","propulsionChance","disallowAutoRepeat"}.Any(k=>e.GetProperty(k).GetBoolean()))
            throw new EngineException("MINING_MODULE_EFFECT","Pinned native mining laser metadata required.");
    }
    public static bool SupportsPolicy(string? policy)=>policy is Policy or MiningCritical.Policy or MiningContinuation.PolicyVersion or MiningContinuation.DeclaredDefaultsPolicy;
    public static bool HasCritical(string policy)=>policy is MiningCritical.Policy or MiningContinuation.PolicyVersion or MiningContinuation.DeclaredDefaultsPolicy;
    public static string? ActivationFailure(WorldState world,ShipState ship,string module){
        var definition=world.MiningModules[ship.Id].Single(m=>m.ModuleId==module);
        if(definition.Role!="gas")return null;
        var graph=NativeModeRuntime.Graph(world,ship,world.FittingGraphs[ship.Id]);var node=graph.Items.Single(n=>n.Id=="module."+module);
        var trace=new DogmaEvaluator(graph).Evaluate(node.Id,763);
        if(!node.Attributes.ContainsKey(763)||trace.UnitId is not null||!double.IsFinite(trace.Value)||trace.Value<0||trace.Value>1024||trace.Value!=Math.Truncate(trace.Value))throw new EngineException("MINING_MODULE_ACTIVE_LIMIT_SOURCE","Explicit native nonnegative integer group limit required.");
        var occupied=world.CollectionCycles.Count(c=>c.DroneId==ship.Id&&c.Status=="pending"&&c.ModuleId is {} id&&graph.Items.Single(n=>n.Id=="module."+id).GroupId==node.GroupId);
        return trace.Value>0&&occupied>=trace.Value?"MINING_MODULE_ACTIVE_LIMIT":null;
    }
    public static MiningModuleSample Sample(DogmaGraph graph,string module,bool critical=false,bool allowDeclaredCriticalDefaults=false){
        var node=graph.Items.Single(n=>n.Id=="module."+module);var eval=new DogmaEvaluator(graph);
        double Read(int id,int unit,bool allowDefault=false){var t=eval.Evaluate(node.Id,id);if((!node.Attributes.ContainsKey(id)&&(!allowDefault||t.Origin!="declared_dogma_default"))||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("MINING_MODULE_ATTRIBUTE","Explicit finite dimensioned source required: "+t.Key);return t.Value;}
        var ms=Read(73,101);var range=Read(54,1);var yield=Read(77,9);var waste=Read(3153,104);var chance=Read(3154,121);var cost=Read(6,114);
        if(ms is <1 or >3600000||range<=0||yield is <=0 or >1e9||waste>1e6||chance>100)throw new EngineException("MINING_MODULE_ATTRIBUTE","Bounded native cycle, range, yield and residue required.");
        MiningCriticalParameters? parameters=null;
        if(critical){
            var probability=Read(5967,127,allowDeclaredCriticalDefaults);var bonus=Read(5969,127,allowDeclaredCriticalDefaults);
            if(bonus>1000000)throw new EngineException("MINING_CRITICAL_PARAMETERS","Bounded additional yield multiplier required.");
            parameters=new(probability,(decimal)bonus){ProbabilityOrigin=allowDeclaredCriticalDefaults?eval.Evaluate(node.Id,5967).Origin:null,BonusYieldOrigin=allowDeclaredCriticalDefaults?eval.Evaluate(node.Id,5969).Origin:null};MiningCritical.Validate(parameters);
        }
        return new(checked((long)Math.Round(ms*1000)),range,(decimal)yield,(decimal)waste,chance/100,cost){Critical=parameters};
    }
    public static MiningModuleSample Sample(WorldState world,ShipState ship,string module){
        var graph=NativeModeRuntime.Graph(world,ship,world.FittingGraphs[ship.Id]);
        CommandBursts.Overlay(graph,world.Effects.Where(e=>e.TargetId==ship.Id&&e.Status=="active"&&e.CommandBurst is not null).ToArray());
        return Sample(graph,module,HasCritical(world.MiningModules[ship.Id].Single(m=>m.ModuleId==module).Policy),world.MiningModules[ship.Id].Single(m=>m.ModuleId==module).Policy==MiningContinuation.DeclaredDefaultsPolicy);
    }
    public static void Validate(WorldState world){
        var physicalIds=world.MiningModules.Values.SelectMany(ms=>ms).Where(m=>m.Crystal is not null).Select(m=>m.Crystal!.Crystal.Id).Concat(world.Ships.SelectMany(s=>s.Abilities).Where(a=>a.Crystal is not null).Select(a=>a.Crystal!.Id)).ToArray();
        if(physicalIds.Distinct(StringComparer.Ordinal).Count()!=physicalIds.Length&&world.MiningModules.Values.SelectMany(ms=>ms).Any(m=>m.Crystal is not null))throw new EngineException("MINING_CRYSTAL_IDENTITY","Mining physical crystal identities must be distinct across the world and installed weapon crystals.");
        if(world.MiningModules.Values.SelectMany(ms=>ms).Any(m=>m.Crystal is not null)&&world.Ships.SelectMany(s=>s.Abilities).SelectMany(a=>a.Effects).Any(e=>e.CommandBurst?.BuffId==25&&Wire.Hash(e.CommandBurst)!=Wire.Hash(NativeCommandBurst.Definition(25))))throw new EngineException("MINING_CRYSTAL_BUFF_DEFINITION","Crystal preservation requires the pinned complete native descriptor before execution.");
        foreach(var (id,modules) in world.MiningModules){
            if(!world.FittingGraphs.TryGetValue(id,out var binding)||!world.CollectionHolds.ContainsKey(id)||world.CollectionEnvironment is null||modules is null||modules.Count is <1 or >8||modules.Select(m=>m.ModuleId).Distinct().Count()!=modules.Count)
                throw new EngineException("MINING_MODULE_BINDING","Native fitting, ordinary cargo and finite sites are required.");
            var ship=world.Ships.Single(s=>s.Id==id);if(ship.Drone is not null||ship.Fighter is not null)throw new EngineException("MINING_MODULE_BINDING","Ship module required.");
            foreach(var m in modules){
                var node=binding.Snapshot.Graph.Items.SingleOrDefault(n=>n.Id=="module."+m.ModuleId);
                if(node is null||node.CategoryId!=7||node.TypeId!=m.TypeId||!SupportsPolicy(m.Policy)||Role(node)!=m.Role)throw new EngineException("MINING_MODULE_BINDING","Mining identity or sourced role differs.");
                if((node.OtherId is not null)!=(m.Crystal is not null))throw new EngineException("MINING_CRYSTAL_BINDING","Loaded mining crystals require complete physical binding.");
                if(m.Crystal is {} crystal){var expected=MiningCrystals.Compile(binding.Snapshot.Graph,m.ModuleId,new(){Id=crystal.Crystal.Id,InitialDamage=crystal.Crystal.InitialDamage});if(Wire.Hash(expected)!=Wire.Hash(crystal))throw new EngineException("MINING_CRYSTAL_BINDING","Crystal source, target list or physical settings differ.");}
                ValidateEffect(m.Effect);if(m.Effect.GetProperty("_key").GetInt32()!=(m.Role=="gas"?2726:67))throw new EngineException("MINING_MODULE_EFFECT","Effect and native collector role differ.");_=Sample(binding.Snapshot.Graph,m.ModuleId,HasCritical(m.Policy),m.Policy==MiningContinuation.DeclaredDefaultsPolicy);
            }
        }
    }
    public static string? Failure(WorldState world,ShipState ship,string module,CollectionSiteState? site){
        var definition=world.MiningModules.GetValueOrDefault(ship.Id)?.SingleOrDefault(m=>m.ModuleId==module);
        if(definition is null)return "MINING_MODULE_UNSUPPORTED";
        if(ship.Destroyed)return "SOURCE_DESTROYED";
        if(!DroneSystem.InSpace(ship))return "SOURCE_NOT_IN_SPACE";
        if(NativeJumpCloaking.Protected(ship,world.TimeUs))return "MINING_JUMP_CLOAK_UNSUPPORTED";
        if(NativeCloaking.ActionFailure(ship,world.TimeUs,CloakedAction.NonOffensiveModule) is {} cloak)return cloak;
        if(ModuleThermal.IsBurned(ship,module))return "MODULE_BURNED_OUT";
        if(NaniteRepairSystem.Pending(world,ship.Id,module))return "NANITE_MODULE_REPAIRING";
        if(site is null||!SensorSystem.Detects(world,ship.Team,site.Definition.Position))return "COLLECTION_TARGET_UNAVAILABLE";
        if(site.Definition.Kind!=definition.Role)return "COLLECTION_RESOURCE_KIND";
        if(MiningCrystals.Failure(world,ship,module,site) is {} crystal)return crystal;
        if((site.Definition.Position-ship.Position).Length()>Sample(world,ship,module).RangeMeters)return "COLLECTION_RANGE";
        return null;
    }
    public static IReadOnlyList<MiningModuleView> Observe(WorldState world,string team)=>world.MiningModules.OrderBy(p=>p.Key,StringComparer.Ordinal)
        .Where(p=>world.Ships.Single(s=>s.Id==p.Key).Team==team).SelectMany(p=>p.Value.OrderBy(m=>m.ModuleId,StringComparer.Ordinal).Select(m=>{
            var cycles=world.CollectionCycles.Where(c=>c.DroneId==p.Key&&c.ModuleId==m.ModuleId).ToArray();
            return new MiningModuleView(p.Key,m.ModuleId,m.Role,m.Policy,Sample(world,world.Ships.Single(s=>s.Id==p.Key),m.ModuleId),Math.Max(0,cycles.Length-64),cycles.TakeLast(64).Select(Wire.Clone).ToArray()){Crystal=MiningCrystals.Observe(world,p.Key,m.ModuleId),DestinationResourceHoldId=CollectionStorage.ModuleDestination(world,p.Key,m.ModuleId)};
        })).ToArray();
}
