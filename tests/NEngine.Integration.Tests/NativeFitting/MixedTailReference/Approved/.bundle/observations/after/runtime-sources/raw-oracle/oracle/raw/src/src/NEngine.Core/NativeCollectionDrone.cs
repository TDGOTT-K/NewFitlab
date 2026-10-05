using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CollectionDroneExperiment(string Policy,IReadOnlyDictionary<string,decimal> PayloadCapacityCubicMeters){ public string? SalvagePolicy {get;init;} }
public sealed record NativeCollectionDroneInput(EveCollectionDroneSource Source,decimal PayloadCapacityCubicMeters,IReadOnlyList<LayerDefense> DefenseLayers)
{
    public bool ExperimentalRuntimeSupported=>true;
    public string Policy=>NativeCollectionDrone.Policy;
    public string? SalvagePolicy=>Source.Role=="salvage"?NativeCollectionDrone.SalvagePolicy:null;
    public string MotionPolicy=>"source_speed_constant_velocity_experiment_no_mass_or_inertia";
    public string SourceCostState=>Source.ActivationCostGJ.State;
    public double? SourceCostGJ=>Source.ActivationCostGJ.Value;
    public double ExperimentalCostGJ=>0;
}
public static class NativeCollectionDrone
{
    public const string Policy="native-mining-kinematic-authored-payload-zero-cost-floor-yield-first-waste-experiment-v1";
    public const string SalvagePolicy="native-salvage-access-minus-authored-difficulty-whole-wreck-payload-experiment-v1";
    public static bool Enabled(EveCollectionDroneSource s,CollectionDroneExperiment p)=>s.Role!="salvage"||p.SalvagePolicy==SalvagePolicy;
    public static void ValidatePolicy(CollectionDroneExperiment? p){
        if(p is null)return;
        if(p.SalvagePolicy is not(null or SalvagePolicy)||p.Policy!=Policy||p.PayloadCapacityCubicMeters is null||p.PayloadCapacityCubicMeters.Count is <1 or >128||p.PayloadCapacityCubicMeters.Any(x=>string.IsNullOrWhiteSpace(x.Key)||x.Value is <=0 or >1_000_000_000))
            throw new EngineException("COLLECTION_DRONE_POLICY","Explicit bounded per-collector payload capacities and kinematic experimental policy required.");
    }
    public static NativeCollectionDroneInput Compile(EveCollectionDroneSource source,CollectionDroneExperiment policy,DogmaEvaluator eval,string item){
        if(!Enabled(source,policy))throw new EngineException("COLLECTION_SALVAGE_UNSUPPORTED","Explicit salvage experiment required; native target probability remains unknown.");
        double Read(int id)=>eval.Evaluate(item,id).Value;
        var layers=ShipMetrics.DefenseAttributes.Select(d=>ShipMetrics.Layer(d.Name,Read(d.Hp),new Dictionary<string,double>{{"em",Read(d.Em)},{"explosive",Read(d.Explosive)},{"kinetic",Read(d.Kinetic)},{"thermal",Read(d.Thermal)}},DamageProfile.Omni)).ToArray();
        return new(Wire.Clone(source),policy.PayloadCapacityCubicMeters[source.InstanceId],layers);
    }
    public static void Validate(NativeDroneBinding binding,ShipState ship,Func<int,double> read){
        var body=binding.Body;var p=body.CollectionDrone!;var s=p.Source;var policy=binding.Experiment.CollectionExperiment;
        ValidatePolicy(policy);
        var node=binding.Snapshot.Graph.Items.Single(n=>n.Id==body.GraphItemId);
        var role=node.GroupId==1159?"salvage":node.RequiredSkills.ContainsKey(3438)&&!node.RequiredSkills.ContainsKey(43702)?"ore":node.RequiredSkills.ContainsKey(43702)&&!node.RequiredSkills.ContainsKey(3438)?"ice":null;
        if(policy is null||!policy.PayloadCapacityCubicMeters.TryGetValue(body.InstanceId,out var capacity)||capacity!=p.PayloadCapacityCubicMeters
            ||node.TypeId!=s.TypeId||node.CategoryId!=18||s.Role!=role||s.InstanceId!=body.InstanceId||s.EffectId!=(role=="salvage"?5163:17)||!Enabled(s,policy)||s.CycleUs!=checked((long)Math.Round(read(73)*1000))||s.RangeMeters!=read(54)
            ||role!="salvage"&&(s.YieldCubicMeters.Value!=read(77)||s.WasteVolumeMultiplier.Value!=read(3153)||s.WasteProbabilityPercent.Value!=read(3154))
            ||role=="salvage"&&(s.SalvageAccessBonus.Value!=read(902)||s.YieldCubicMeters.State!="not_applicable"||s.YieldCubicMeters.Value is not null||s.WasteVolumeMultiplier.Value is not null||s.WasteProbabilityPercent.Value is not null)
            ||s.ActivationCostGJ.State!="unknown"||s.ActivationCostGJ.Value is not null||body.MassKilograms is not null||body.InertiaModifier is not null
            ||ship.PhysicalMotion is not null||ship.InertiaSeconds is not null||ship.Abilities.Count!=0)
            throw new EngineException("COLLECTION_DRONE_BINDING","Collection source, authored capacity or explicit non-inertial motion policy differs.");
        var evaluator=new DogmaEvaluator(binding.Snapshot.Graph);
        if(role=="salvage")foreach(var (value,unit) in new[]{(s.YieldCubicMeters,"m3"),(s.WasteVolumeMultiplier,"multiplier"),(s.WasteProbabilityPercent,"percent")})
            if(value!=new CollectionSourceValue("not_applicable",null,unit,null,null))throw new EngineException("COLLECTION_DRONE_BINDING","Mining values are not applicable to salvage.");
        foreach(var (value,id,unit) in (role=="salvage"?new[]{(s.SalvageAccessBonus,902,"percent")}:new[]{(s.YieldCubicMeters,77,"m3"),(s.WasteVolumeMultiplier,3153,"multiplier"),(s.WasteProbabilityPercent,3154,"percent")}))
            if(value.State!="known"||value.Unit!=unit||value.Reason is not null||Wire.Hash(value.Trace)!=Wire.Hash(evaluator.Evaluate(body.GraphItemId,id)))throw new EngineException("COLLECTION_DRONE_BINDING","Retained collection value provenance differs.");
        foreach(var row in ShipMetrics.DefenseAttributes){var l=p.DefenseLayers.Single(x=>x.Layer==row.Name);if(l.Hitpoints!=read(row.Hp)||l.Resonances["em"]!=read(row.Em)||l.Resonances["explosive"]!=read(row.Explosive)||l.Resonances["kinetic"]!=read(row.Kinetic)||l.Resonances["thermal"]!=read(row.Thermal))throw new EngineException("COLLECTION_DRONE_BINDING","Collector defenses differ from the source.");}
    }
    public static (long CycleUs,double Range,decimal? Yield,decimal? Waste,double? Chance,double? SalvageAccess) Sample(WorldState world,ShipState ship){
        var binding=world.NativeDrones[ship.Id];var owner=world.Ships.Single(s=>s.Id==ship.Drone!.Settings.OwnerId);
        var eval=new DogmaEvaluator(NativeDroneRuntime.CarrierGraph(world,owner));
        double R(int id)=>eval.Evaluate(binding.Body.GraphItemId,id).Value;
        var cycle=R(73);var range=R(54);
        if(binding.Body.CollectionDrone!.Source.Role=="salvage"){var access=R(902);if(!double.IsFinite(cycle)||cycle is <1 or >3600000||!double.IsFinite(range)||range<=0||!double.IsFinite(access)||access is <0 or >1000)throw new EngineException("COLLECTION_RUNTIME_SOURCE","Invalid live salvage source.");return (checked((long)Math.Round(cycle*1000)),range,null,null,null,access);}
        var yield=R(77);var waste=R(3153);var chance=R(3154);
        if(!double.IsFinite(cycle)||cycle is <1 or >3600000||!double.IsFinite(range)||range<=0||!double.IsFinite(yield)||yield is <=0 or >1e9||!double.IsFinite(waste)||waste is <0 or >1e6||!double.IsFinite(chance)||chance is <0 or >100)
            throw new EngineException("COLLECTION_RUNTIME_SOURCE","Invalid live collection source values.");
        return (checked((long)Math.Round(cycle*1000)),range,(decimal)yield,(decimal)waste,chance/100,null);
    }
}
