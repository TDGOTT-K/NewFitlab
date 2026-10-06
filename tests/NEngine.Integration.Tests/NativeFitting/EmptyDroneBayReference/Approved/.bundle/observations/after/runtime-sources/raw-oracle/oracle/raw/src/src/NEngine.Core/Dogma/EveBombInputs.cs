using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveBombPayload(int TypeId,string Kind,double SpeedMetersPerSecond,double FlightSeconds,double BlastRadiusMeters,
    double ExplosionRadiusMeters,double SignatureRadiusMeters,double TypeRadiusMeters,DamageVector Components,LayeredDefense Defense,
    double? NeutralizerAmountGj,SensorStrengths? LockbreakerStrengths,int? TargetResistanceAttributeId,SdeRecordSource TypeSource)
{
    public double VolleyDamage=>Components.Total;
    public double NominalPathMeters=>AttributeEvaluator.Finite(SpeedMetersPerSecond*FlightSeconds);
    public string VelocityUnitBinding=>"sde_attr37_legacy_unit11_display_m_per_s";
    public string DamageApplication=>"signature_limited_velocity_independent_explicit_native_bomb_policy_required";
    public string UtilityApplication=>TypeId==27922?"one_shot_sensor_probability_lockbreak_explicit_point_policy_required":TypeId==27924?"full_neutralization_with_receiver_2045_explicit_point_policy_required":"source_parameters_only_receiver_distance_and_lockbreak_lifecycle_not_yet_admitted";
}
public sealed record EveBombLauncherProjection(string InstanceId,int TypeId,int ChargeTypeId,double CycleSeconds,double ReactivationDelaySeconds,
    double CapacitorPerActivation,int MagazineCharges,double MagazineCubicMeters,double ChargeCubicMeters,double ReloadSeconds,
    double MinimumLaunchSpeedMetersPerSecond,bool DisallowRepeatingActivation,bool DisallowInEmpireSpace,bool AllowInFullyCorruptedLowSec,
    double SignatureAdditionMeters,EveBombPayload Payload,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>EveBombInputs.RuleVersion;
    public bool RuntimeSupported=>Payload.Kind=="damage"||Payload.TypeId is 27924 or 27922;
    public string Scope=>"fitted_source_inputs_distinct_cycle_reactivation_reload_and_fuse_no_assumed_launch_rate";
}
public sealed record EveBombInput(EveDataBinding Source,EveFitRequest Request,string FitHash,EveFittingGraphSnapshot Snapshot,
    Dictionary<string,EveBombLauncherProjection> Launchers,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string RuleVersion { get; init; }=EveBombInputs.RuleVersion;
    public bool RuntimeSupported=>Launchers.Count>0&&Launchers.Values.All(p=>p.RuntimeSupported);
}

public static class EveBombInputs
{
    public const string RuleVersion="native-bomb-input-v4";
    public static bool ChargeGroup(int group)=>group is 90 or 863 or 864;
    static bool Number(JsonElement e,string key,int expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
    static bool Text(JsonElement e,string key,string expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString()==expected;
    static void Defaults(SdeStore store,int type,int effect){
        var defaults=SdeCompiler.Array(store.Read("typeDogma",type),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(defaults.Length!=1||!Number(defaults[0],"effectID",effect))throw new EngineException("BOMB_METADATA","Exact default bomb activation required.");
    }
    static double Explicit(DogmaGraph graph,DogmaItem item,int id,int? unit){
        if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit||!item.Attributes.TryGetValue(id,out var v)||!double.IsFinite(v.Value)||v.Value<0)
            throw new EngineException("BOMB_ATTRIBUTE","Explicit nonnegative bomb parameter with bound unit required: "+item.Id+"/"+id);
        return v.Value;
    }
    public static void ValidateLauncher(SdeStore store,DogmaGraph graph,DogmaItem module){
        if(module.CategoryId!=7||module.GroupId!=862||!module.RequiredSkills.ContainsKey(28073))throw new EngineException("BOMB_MODULE","Native bomb launcher required.");
        Defaults(store,module.TypeId,101);var e=store.Read("dogmaEffects",101);
        if(!Text(e,"name","useMissiles")||!Number(e,"effectCategoryID",1)||!Number(e,"dischargeAttributeID",6)||!Number(e,"durationAttributeID",51)
            ||e.TryGetProperty("modifierInfo",out var mods)&&mods.GetArrayLength()!=0)throw new EngineException("BOMB_METADATA","Launcher activation differs from official useMissiles binding.");
        var required=Explicit(graph,module,1298,115);
        if(required!=834||graph.Items.Single(i=>i.Id=="ship").GroupId!=required)throw new EngineException("BOMB_HULL","Bomb launcher requires an explicitly allowed stealth bomber hull.");
        foreach(var (id,unit) in new (int,int?)[]{(51,101),(669,101),(38,9),(1795,101),(2608,10),(983,1)})
            if(Explicit(graph,module,id,unit)<=0)throw new EngineException("BOMB_ATTRIBUTE","Positive launcher timing, capacity, minimum speed and signature addition required.");
        foreach(var (id,unit) in new (int,int?)[]{(56,null),(1014,137),(1074,137),(5599,null)})
            if(Explicit(graph,module,id,unit)!=1)throw new EngineException("BOMB_FLAGS","Pinned one-charge, non-repeating and space eligibility metadata required.");
    }
    public static void ValidatePair(SdeStore store,DogmaGraph graph,DogmaItem module,DogmaItem charge){
        ValidateLauncher(store,graph,module);
        if(charge.CategoryId!=8||!ChargeGroup(charge.GroupId)||!charge.RequiredSkills.ContainsKey(28073)
            ||!new[]{604,605,606,609,610}.Any(id=>module.Attributes.TryGetValue(id,out var v)&&v.Value==charge.GroupId))throw new EngineException("BOMB_CHARGE","Charge must belong to a bomb group explicitly allowed by the launcher.");
        Defaults(store,charge.TypeId,2971);var e=store.Read("dogmaEffects",2971);
        if(!Text(e,"name","bombLaunching")||!Number(e,"effectCategoryID",1)||!Text(e,"guid","effects.MissileDeployment")
            ||e.TryGetProperty("modifierInfo",out var mods)&&mods.GetArrayLength()!=0)throw new EngineException("BOMB_METADATA","Bomb charge activation identity differs.");
        if(Explicit(graph,charge,137,115)!=module.GroupId)throw new EngineException("BOMB_CHARGE","Charge launcher-group reference differs.");
        foreach(var (id,unit) in new (int,int?)[]{(9,113),(265,113),(37,11),(281,101),(99,1),(107,1),(654,1),(552,1),(161,9)})
            if(Explicit(graph,charge,id,unit)<=0)throw new EngineException("BOMB_ATTRIBUTE","Positive explicit bomb body, flight, radius and volume required.");
        foreach(var id in new[]{114,116,117,118})_=Explicit(graph,charge,id,113);
        if(charge.GroupId==864){if(Explicit(graph,charge,97,114)<=0||Explicit(graph,charge,2138,119)!=2045)throw new EngineException("BOMB_UTILITY","Void bomb must bind positive neutralization and energy resistance.");}
        if(charge.GroupId==863){foreach(var id in new[]{238,239,240,241})if(Explicit(graph,charge,id,null)<=0)throw new EngineException("BOMB_UTILITY","Positive lockbreaker strengths required.");
            if(Explicit(graph,charge,2138,119)!=2253)throw new EngineException("BOMB_UTILITY","Lockbreaker resistance reference differs.");}
    }
    public static EveBombLauncherProjection Project(SdeStore store,DogmaEvaluator evaluator,DogmaItem module,DogmaItem charge,EveFitItem input)
        =>Project(evaluator,module,charge,input,store.Read("types",charge.TypeId).GetProperty("radius").GetDouble(),store.Source("types",charge.TypeId));
    public static EveBombLauncherProjection Project(DogmaEvaluator evaluator,DogmaItem module,DogmaItem charge,EveFitItem input,double radius,SdeRecordSource typeSource){
        var keys=new List<string>();
        double Read(string item,int id,int? unit,bool allowDefault=false){
            var t=evaluator.Evaluate(item,id);keys.Add(t.Key);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0||!allowDefault&&t.Origin=="declared_dogma_default")throw new EngineException("BOMB_VALUE","Invalid or unsourced fitted bomb parameter: "+t.Key);
            return t.Value;
        }
        double M(int id,int? unit,bool allowDefault=false)=>Read(module.Id,id,unit,allowDefault);
        double C(int id,int? unit,bool allowDefault=false)=>Read(charge.Id,id,unit,allowDefault);
        var cycle=M(51,101)/1000;var delay=M(669,101)/1000;var reload=M(1795,101)/1000;var capacity=M(38,9);var volume=C(161,9);var cost=M(6,114,true);
        if(cycle is <.001 or >3600||delay is <0 or >3600||reload is <=0 or >3600||M(56,null)!=1||M(1014,137)!=1||M(1074,137)!=1||M(5599,null)!=1)
            throw new EngineException("BOMB_VALUE","Admitted launcher timing and flags required.");
        var components=new DamageVector(C(114,113),C(116,113),C(117,113),C(118,113));components.Validate();
        if(components.Total<=0)throw new EngineException("BOMB_VALUE","Positive physical damage payload required even for utility bombs.");
        var speed=C(37,11);var flight=C(281,101)/1000;var blast=C(99,1);var explosion=C(654,1);var signature=C(552,1);
        if(speed<=0||flight is <.001 or >3600||blast<=0||C(107,1)!=blast||explosion<=0||signature<=0)throw new EngineException("BOMB_VALUE","Invalid bomb flight or conflicting spatial radius fields.");
        var defense=new LayeredDefense(LayeredDamage.RuleVersion,ShipMetrics.DefenseAttributes.Select(row=>{
            var hp=C(row.Hp,113,row.Name=="shield");
            return new DefenseLayer(row.Name,hp,hp,new(C(row.Em,108,true),C(row.Explosive,108,true),C(row.Kinetic,108,true),C(row.Thermal,108,true)));
        }).ToList());LayeredDamage.Validate(defense);
        double? neutral=charge.GroupId==864?C(97,114):null;
        var ecm=charge.GroupId==863?new SensorStrengths(C(241,null),C(239,null),C(240,null),C(238,null)):null;
        int? resistance=charge.GroupId==864?2045:charge.GroupId==863?2253:null;
        if(resistance is int r&&C(2138,119)!=r)throw new EngineException("BOMB_UTILITY","Dynamic receiver reference is unsupported.");
        if(neutral<=0||ecm is not null&&new[]{ecm.Radar,ecm.Ladar,ecm.Magnetometric,ecm.Gravimetric}.Any(v=>v<=0))throw new EngineException("BOMB_UTILITY","Positive fitted utility strength required.");
        if(!double.IsFinite(radius)||radius<=0)throw new EngineException("BOMB_BODY","Explicit positive type radius required.");
        var payload=new EveBombPayload(charge.TypeId,charge.GroupId==864?"energy":charge.GroupId==863?"lockbreaker":"damage",speed,flight,blast,explosion,signature,radius,components,defense,neutral,ecm,resistance,typeSource);
        return new(input.Id,input.TypeId,charge.TypeId,cycle,delay,cost,EveReload.MagazineCharges(capacity,volume),capacity,volume,reload,M(2608,10),true,true,true,M(983,1),payload,keys.Distinct().ToArray());
    }
    public static EveBombInput Compile(SdeStore store,EveFitRequest request){
        var fit=Wire.Clone(request);if(fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))throw new EngineException("BOMB_INPUT","Fixed cold fitting without timed boosters required.");
        var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;
        if(analysis.BombLaunchers.Count==0)throw new EngineException("BOMB_INPUT","At least one loaded online bomb launcher required.");
        var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(analysis.BombLaunchers.Values.SelectMany(p=>p.AttributeKeys));
        while(pending.TryDequeue(out var key)){
            if(traces.ContainsKey(key))continue;
            if(!analysis.Attributes.TryGetValue(key,out var trace))throw new EngineException("BOMB_TRACE","Missing bomb dependency.");
            traces.Add(key,trace);foreach(var d in trace.Dependencies)pending.Enqueue(d);
        }
        return new(compiled.Source,fit,compiled.FitHash,compiled.ExportGraph(),analysis.BombLaunchers,traces);
    }
    public static void Verify(SdeStore store,EveBombInput input){
        if(input.RuleVersion!=RuleVersion||Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))throw new EngineException("BOMB_BINDING","Bomb input differs from its complete retained fitting and pinned source.");
    }
}
