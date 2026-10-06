using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveDroneBayProjection(double CapacityCubicMeters,double BandwidthMegabitsPerSecond,int MaximumActive,double ControlRangeMeters);
public sealed record EveDroneBodyInput(string InstanceId,string GraphItemId,EveDroneProjection? Combat,
    double? MassKilograms,double? InertiaModifier,double ShieldCapacity,double ShieldRechargeSeconds,
    double CapacitorCapacity,double CapacitorRechargeSeconds,double? EntityAttackRangeMeters,double? EntityFlyRangeMeters,
    double? EntityChaseMaxDistanceMeters,double ProximityRangeMeters)
{
    public NativeCollectionDroneInput? CollectionDrone {get;init;}
    public NativeRepairDroneInput? RepairDrone {get;init;}
    public NativeEwarDroneInput? EwarDrone {get;init;}
    public NativeEcmEnergyDroneInput? EcmEnergyDrone {get;init;}
    public string DistanceUnitBinding=>"sde_entityAttackRange_247_and_entityFlyRange_416_legacy_unitless_distance_meters";
    public string MotionScope=>"raw_fitted_parameters_no_drone_acceleration_or_ai_policy_certification";
}
public sealed record EveDroneRuntimeInput(EveDataBinding Source,EveFitRequest Request,string FitHash,EveDroneBayProjection Bay,
    IReadOnlyList<EveDroneBodyInput> Drones,EveFittingGraphSnapshot Snapshot,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string? UtilityPolicy {get;init;}
    public CollectionDroneExperiment? CollectionExperiment {get;init;}
    public List<EveDroneEntityProjection> UnavailableInventory { get; init; } = [];
    public string RuleVersion { get; init; }=EveDroneInputs.RuleVersion;
    public bool NativeBattleAssemblySupported=>true;
    public bool AllDroneRolesSupported=>UnavailableInventory.Count==0;
    public string RequiredBattleExperiment=>NativeDroneRuntime.Policy;
    public string Scope=>"source_bound_drone_bodies_optional_repair_and_ewar_actions_and_unavailable_bay_inventory_no_runtime_ai";
}
public static class EveDroneInputs
{
    public const string RuleVersion="native-drone-runtime-input-v9";
    public static EveDroneRuntimeInput Compile(SdeStore store,EveFitRequest request,string? utilityPolicy=null,CollectionDroneExperiment? collectionExperiment=null){
        if(utilityPolicy is not(null or NativeRepairDrone.Policy or NativeEwarDrone.Policy or NativeEcmEnergyDrone.Policy))throw new EngineException("REPAIR_DRONE_POLICY","Recognized explicit utility policy required.");
        NativeCollectionDrone.ValidatePolicy(collectionExperiment);
        var fit=Wire.Clone(request);
        if(fit.Drones.Count==0||fit.Boosters.Count!=0)throw new EngineException("EVE_DRONE_RUNTIME_INPUT","A nonempty drone roster without timed boosters is required.");
        var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;var snapshot=compiled.ExportGraph();var evaluator=new DogmaEvaluator(snapshot.Graph);
        var collection=collectionExperiment is null?null:EveCollectionDroneInputs.Compile(store,fit);
        if(collectionExperiment is not null&&!collection!.Drones.Where(d=>NativeCollectionDrone.Enabled(d,collectionExperiment!)).Select(d=>d.InstanceId).Order(StringComparer.Ordinal).SequenceEqual(collectionExperiment.PayloadCapacityCubicMeters.Keys.Order(StringComparer.Ordinal)))throw new EngineException("COLLECTION_DRONE_POLICY","Explicit capacities must exactly cover policy-enabled collectors.");
        var unavailable=analysis.DroneEntities.Values.Where(d=>!d.NativeBattleFamilySupported&&!(collectionExperiment is not null&&collection!.Drones.Any(c=>c.InstanceId==d.InstanceId&&NativeCollectionDrone.Enabled(c,collectionExperiment!)))&&!(analysis.UtilityDrones.TryGetValue(d.InstanceId,out var u)&&(NativeEwarDrone.RepairEnabled(utilityPolicy)&&NativeRepairDrone.Recognized(u.EffectId)||NativeEwarDrone.Enabled(utilityPolicy)&&NativeEwarDrone.Recognized(u.EffectId)||utilityPolicy==NativeEcmEnergyDrone.Policy&&NativeEcmEnergyDrone.Recognized(u.EffectId)))).OrderBy(d=>d.InstanceId,StringComparer.Ordinal).ToList();
        if(unavailable.Any(d=>d.Deployed))throw new EngineException("UTILITY_DRONE_NATIVE_BATTLE_UNSUPPORTED","Unavailable utility drones must remain in bay.");
        var bodies=new List<EveDroneBodyInput>();
        double Read(string item,int id,int? unit,bool positive=false){
            var trace=evaluator.Evaluate(item,id);
            if(trace.UnitId!=unit||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)||trace.Value<0||positive&&trace.Value<=0)
                throw new EngineException("EVE_DRONE_RUNTIME_ATTRIBUTE","Explicit correctly dimensioned drone runtime attribute required: "+trace.Key);
            return trace.Value;
        }
        foreach(var key in new[]{("pilot",458,1), ("pilot",352,(int?)null),("ship",283,9),("ship",1271,128)})evaluator.Evaluate(key.Item1,key.Item2);
        foreach(var drone in fit.Drones.OrderBy(d=>d.Id,StringComparer.Ordinal)){
            if(unavailable.Any(d=>d.InstanceId==drone.Id))continue;
            var item="drone."+drone.Id;var projection=analysis.Drones.GetValueOrDefault(drone.Id);
            var node=snapshot.Graph.Items.Single(i=>i.Id==item);
            var role=projection is null?EveUtilityDrones.Validate(store,node):null;
            var collector=collection?.Drones.FirstOrDefault(c=>c.InstanceId==drone.Id&&NativeCollectionDrone.Enabled(c,collectionExperiment!));
            var collected=collector is null?null:NativeCollectionDrone.Compile(collector,collectionExperiment!,evaluator,item);
            var repair=role is not null&&NativeRepairDrone.Recognized(role.EffectId)?NativeRepairDrone.Compile(store,evaluator,node,role):null;
            var ewar=role is not null&&NativeEwarDrone.Recognized(role.EffectId)?NativeEwarDrone.Compile(store,evaluator,node,role):null;
            var ecmEnergy=role is not null&&NativeEcmEnergyDrone.Recognized(role.EffectId)?NativeEcmEnergyDrone.Compile(store,evaluator,node,role):null;
            bodies.Add(new(drone.Id,item,projection,collected is null?Read(item,4,2,true):null,collected is null?Read(item,70,104,true):null,Read(item,263,113,true),Read(item,479,101,true)/1000,
                Read(item,482,114,true),Read(item,55,101,true)/1000,repair is null&&collected is null?Read(item,247,null):null,collected is null?Read(item,416,null):null,collected is null?Read(item,665,1):null,Read(item,154,1)){CollectionDrone=collected,RepairDrone=repair,EwarDrone=ewar,EcmEnergyDrone=ecmEnergy});
            foreach(var attribute in (collected is null?new[]{37,508,552,9,265,161,1272}:new[]{37,552,9,265,161,1272}).Concat(collected is not null?(collected.Source.Role=="salvage"?new[]{73,54,902}:new[]{73,54,77,3153,3154}):repair is not null?new[]{6,73,NativeRepairDrone.AmountAttribute(repair.Layer)}:ewar is not null?new[]{73,2138}.Concat(NativeEwarDrone.Channels(ewar.EffectId).Select(x=>x.Attribute)):ecmEnergy is not null?new[]{NativeEcmEnergyDrone.CycleAttribute(ecmEnergy.EffectId),NativeEcmEnergyDrone.RangeAttribute(ecmEnergy.EffectId)}:new[]{54,158,160,51,64,114,116,117,118}))evaluator.Evaluate(item,attribute);
        }
        return new(compiled.Source,fit,compiled.FitHash,analysis.DroneBay!,bodies,snapshot,evaluator.Traces()){UnavailableInventory=unavailable,UtilityPolicy=utilityPolicy,CollectionExperiment=collectionExperiment is null?null:Wire.Clone(collectionExperiment)};
    }
    public static void Verify(SdeStore store,EveDroneRuntimeInput input){
        if(input is null||input.Request is null||Wire.Hash(Compile(store,input.Request,input.UtilityPolicy,input.CollectionExperiment))!=Wire.Hash(input))
            throw new EngineException("EVE_DRONE_RUNTIME_BINDING","Drone runtime inputs differ from their complete fitting graph, instance values or pinned source.");
    }
}
