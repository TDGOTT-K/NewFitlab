using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveInterdictionEmitterProjection(string InstanceId,int TypeId,bool Active,double CycleSeconds,double CapacitorPerCycle,double RadiusMeters,double SignatureBonusPercent)
{
    public string RuleVersion=>EveInterdictionEmitter.RuleVersion;
    public bool DisallowRemoteAssistance=>true;
    public CapacitorConsumer Consumer=>new(InstanceId,3380,CapacitorPerCycle,CycleSeconds,CapacitorPerCycle/CycleSeconds);
}
public static class EveInterdictionEmitter
{
    public const string RuleVersion="native-unscripted-hic-field-input-v1";
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        bool Number(string key,int value)=>effect.TryGetProperty(key,out var x)&&x.TryGetInt32(out var i)&&i==value;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=899||!module.RequiredSkills.ContainsKey(11446)
            ||!Number("_key",3380)||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)||!Number("rangeAttributeID",103)
            ||effect.GetProperty("name").GetString()!="warpDisruptSphere"||effect.TryGetProperty("modifierInfo",out _)
            ||new[]{"isWarpSafe","isAssistance","disallowAutoRepeat","rangeChance","electronicChance","propulsionChance"}.Any(k=>!effect.TryGetProperty(k,out var x)||x.ValueKind!=JsonValueKind.False)
            ||!effect.TryGetProperty("isOffensive",out var offensive)||offensive.ValueKind!=JsonValueKind.True)
            throw new EngineException("HIC_FIELD_METADATA","Exact field-generator metadata required.");
        double Value(int id,int? unit){if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit||!module.Attributes.TryGetValue(id,out var a)||!double.IsFinite(a.Value))throw new EngineException("HIC_FIELD_ATTRIBUTE","Explicit native field parameters required.");return a.Value;}
        if(Value(1298,115)!=894||graph.Items.Single(i=>i.Id=="ship").GroupId!=894)throw new EngineException("HIC_FIELD_HULL","Official heavy interdictor hull group required.");
        if(Value(6,114)<0||Value(73,101)<=0||Value(103,1)<=0||Value(554,124)<0||Value(854,137)!=1
            ||Value(1076,121)!=0||Value(1131,105)!=0||Value(1164,105)!=0||Value(1270,105)!=0
            ||Value(1074,137)!=1||Value(5561,137)!=1||Value(5599,null)!=1)
            throw new EngineException("HIC_FIELD_ATTRIBUTE","Only current zero mass/speed penalties, positive range/cycle and explicit support/security restrictions admitted.");
        if(graph.Items.Any(i=>i.OtherId==module.Id&&i.CategoryId==8&&i.GroupId!=908))throw new EngineException("HIC_FIELD_SCRIPT_UNSUPPORTED","Only verified focused scripts can alter the static source graph.");
    }
    // Imperative effect adapter: the SDE provides source values, but not modifierInfo for 3380.
    public static IReadOnlyList<DogmaModifier> Modifiers(DogmaItem module)=>[
        new(module.Id+".3380.signature",module.Id,554,"ship",552,6,true,3380),
        new(module.Id+".3380.assistance",module.Id,854,"ship",854,7,false,3380)];
    public static EveInterdictionEmitterProjection Project(DogmaEvaluator e,DogmaItem module,EveFitItem input){
        if(input.ChargeTypeId is not null)throw new EngineException("HIC_FIELD_INPUT","Only unscripted field mode admitted by this projection.");
        double Read(int id,int unit){var t=e.Evaluate(module.Id,id);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Origin=="declared_dogma_default")throw new EngineException("HIC_FIELD_ATTRIBUTE","Explicit fitted field parameters required.");return t.Value;}
        var p=new EveInterdictionEmitterProjection(input.Id,input.TypeId,input.Active,Read(73,101)/1000,Read(6,114),Read(103,1),Read(554,124));
        if(p.CycleSeconds is <.001 or >3600||p.CapacitorPerCycle is <0 or >1e9||p.RadiusMeters is <=0 or >1e9||p.SignatureBonusPercent is <0 or >1000||Read(854,137)!=1)
            throw new EngineException("HIC_FIELD_ATTRIBUTE","Bounded native field cycle, radius, cost, signature and support restriction required.");
        return p;
    }
}
