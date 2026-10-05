using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveRepairProjection(string InstanceId,int TypeId,int EffectId,bool Active,RepairPayload Payload,double CycleSeconds,double CapacitorPerCycle)
{
    public RemoteRepairRange? RemoteRange { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveAncillaryRepairProjection? Ancillary { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveRepairSpoolProjection? Spool { get; init; }
    public double NominalHpPerSecond=>RepairSystem.Rate(Payload.Amount,CycleSeconds);
    public double ActiveHpPerSecond=>Active?NominalHpPerSecond:0;
    public double CapacitorPerSecond=>AttributeEvaluator.Finite(CapacitorPerCycle/CycleSeconds);
    public double? HitpointsPerCapacitor=>CapacitorPerCycle>0?AttributeEvaluator.Finite(Payload.Amount/CapacitorPerCycle):null;
}

/// <summary>Explicit static bindings for conventional local and remote repair effects.</summary>
public static class EveRepairs
{
    public const string RuleVersion="eve-repair-v5";
    public static bool Recognized(int effectId)=>effectId is 7166 or 4 or 26 or 27 or 6185 or 6186 or 6188||EveAncillaryRepairs.Recognized(effectId);
    public static void RequireRuntime(EveRepairProjection repair,string? ancillaryPolicy=null,string? mutadaptivePolicy=null){
        if(repair.EffectId==7166&&mutadaptivePolicy==NativeMutadaptiveRepair.Policy)return;
        if(repair.Ancillary?.ChargeTypeId is not null&&
            (NativeAncillaryRepair.Local(repair.EffectId)&&ancillaryPolicy is NativeAncillaryRepair.Policy or NativeAncillaryRepair.RemotePolicy
                ||NativeAncillaryRepair.Remote(repair.EffectId)&&ancillaryPolicy==NativeAncillaryRepair.RemotePolicy))return;
        if(repair.EffectId is 7166||EveAncillaryRepairs.Recognized(repair.EffectId))throw new EngineException("EVE_REPAIR_RUNTIME_UNVERIFIED","Selected repair requires its independently admitted native lifecycle, finite supply and explicit experiment policy.");
    }
    private static (int Group,string Layer,string Timing,int Amount,int Skill,bool Remote) Kind(int effectId)=>effectId switch{
        4=>(40,"shield","start",68,3416,false),27=>(62,"armor","end",84,3393,false),
        26=>(63,"hull","end",83,3393,false),6185=>(585,"hull","end",83,27902,true),
        6186=>(41,"shield","start",68,3422,true),6188=>(325,"armor","end",84,16069,true),
        7166=>(2018,"armor","end",84,16069,true),
        4936=>(1156,"shield","start",68,3416,false),5275=>(1199,"armor","end",84,3393,false),
        6652=>(1697,"shield","start",68,3422,true),6651=>(1698,"armor","end",84,16069,true),
        _=>throw new EngineException("EVE_REPAIR_UNSUPPORTED","Conventional local or remote repair required.")
    };
    internal static int AmountAttribute(int effectId)=>Kind(effectId).Amount;
    // Advanced families declare their specialist skill; the verified basic family
    // is still present in its SDE prerequisite graph. This is admission only,
    // not a request to apply basic-skill modifiers to indirect targets.
    private static bool RequiresSkill(DogmaGraph graph,DogmaItem module,int expected){
        var pending=new Queue<int>(module.RequiredSkills.Keys);var seen=new HashSet<int>();
        while(pending.TryDequeue(out var id)){
            if(id==expected)return true;if(!seen.Add(id))continue;
            var skill=graph.Items.SingleOrDefault(i=>i.Id=="skill."+id&&i.CategoryId==16&&i.TypeId==id);
            if(skill is not null)foreach(var prerequisite in skill.RequiredSkills.Keys)pending.Enqueue(prerequisite);
        }
        return false;
    }
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault)
    {
        var kind=Kind(effect.GetProperty("_key").GetInt32());
        var effectId=effect.GetProperty("_key").GetInt32();
        if(effectId==EveMutadaptiveRepair.EffectId)EveMutadaptiveRepair.Validate(graph,module,effect);
        if(EveAncillaryRepairs.Recognized(effectId)){
            var expected=effectId switch{4936=>("fueledShieldBoosting","effects.ShieldBoosting"),5275=>("fueledArmorRepair","effects.ArmorRepair"),
                6651=>("shipModuleAncillaryRemoteArmorRepairer","effects.RemoteArmourRepair"),_=>("shipModuleAncillaryRemoteShieldBooster","effects.ShieldTransfer")};
            if(!effect.TryGetProperty("name",out var n)||n.GetString()!=expected.Item1||!effect.TryGetProperty("guid",out var g)||g.GetString()!=expected.Item2)
                throw new EngineException("EVE_REPAIR_METADATA","Ancillary repair effect signature differs from the reviewed source.");
            EveAncillaryRepairs.Validate(graph,module);
        }
        if(kind.Layer=="hull"&&(!effect.TryGetProperty("name",out var name)||name.GetString()!=(kind.Remote?"shipModuleRemoteHullRepairer":"structureRepair")
            ||!effect.TryGetProperty("guid",out var guid)||guid.GetString()!=(kind.Remote?"effects.RemoteHullRepair":"effects.StructureRepair")))
            throw new EngineException("EVE_REPAIR_METADATA","Hull repair effect signature differs from the reviewed source.");
        bool Number(string key,int expected)=>effect.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out var n)&&n==expected;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=kind.Group||!RequiresSkill(graph,module,kind.Skill)
            ||!Number("effectCategoryID",kind.Remote?2:1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||effect.TryGetProperty("modifierInfo",out var modifiers)&&(modifiers.ValueKind!=JsonValueKind.Array||modifiers.GetArrayLength()!=0)
            ||effect.TryGetProperty("fittingUsageChanceAttributeID",out _)
            ||(kind.Remote? !Number("rangeAttributeID",54)||effectId!=7166&&!Number("falloffAttributeID",2044)||!Number("resistanceAttributeID",2116)
                ||!effect.TryGetProperty("rangeChance",out var chance)||chance.ValueKind!=JsonValueKind.False
                :new[]{"rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _))))
            throw new EngineException("EVE_REPAIR_METADATA","Repair effect metadata or module family differs from the verified binding.");
        var required=new List<(int Id,int Unit,bool Positive)>{(kind.Amount,113,true),(73,101,true),(6,114,false)};
        if(kind.Remote)required.AddRange([(54,1,false),(2044,1,false)]);
        foreach(var (id,unit,positive) in required){
            if(!module.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value)||(positive?value.Value<=0:value.Value<0)
                ||!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit)
                throw new EngineException("EVE_REPAIR_ATTRIBUTE",$"Explicit valid {module.Id}/{id} with unit {unit} required.");
        }
    }
    public static EveRepairProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input,int effectId)
    {
        var kind=Kind(effectId);
        double Read(int attr,int unit){var trace=evaluator.Evaluate(module.Id,attr);if(trace.UnitId!=unit)throw new EngineException("EVE_REPAIR_UNIT",trace.Key);return trace.Value;}
        if(kind.Remote&&effectId!=7166&&new[]{2796,2797}.Any(a=>Read(a,127)!=0))throw new EngineException("EVE_REPAIR_SPOOL_UNSUPPORTED","Nonzero repair spool parameters require their own lifecycle adapter.");
        var payload=new RepairPayload(kind.Layer,kind.Remote?"remote":"self",kind.Timing,Read(kind.Amount,113),kind.Remote?"completion":"activation",kind.Remote?Read(2044,1):null);RepairSystem.ValidatePayload(payload);
        var cycle=Read(73,101)/1000;var capacitor=Read(6,114);
        if(!double.IsFinite(cycle)||cycle<=0||!double.IsFinite(capacitor)||capacitor<0)throw new EngineException("EVE_REPAIR_VALUE",module.Id);
        var range=kind.Remote?RemoteRepairMath.Apply(0,0,Read(54,1),payload.FalloffMeters!.Value).Range:null;
        var projection=new EveRepairProjection(input.Id,input.TypeId,effectId,input.Active,payload,cycle,capacitor){RemoteRange=range};
        if(effectId==7166)return projection with{Spool=EveMutadaptiveRepair.Project(evaluator,module,projection)};
        return EveAncillaryRepairs.Recognized(effectId)?projection with{Ancillary=EveAncillaryRepairs.Project(evaluator,module,input,projection)}:projection;
    }
}
