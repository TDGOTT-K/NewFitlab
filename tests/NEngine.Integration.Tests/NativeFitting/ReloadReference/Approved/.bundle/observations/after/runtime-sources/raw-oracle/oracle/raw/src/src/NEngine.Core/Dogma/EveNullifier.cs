using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveNullifierProjection(string InstanceId,int TypeId,bool Active,double CapacitorPerActivation,double DurationSeconds,double ReactivationDelaySeconds)
{
    public double NaturalRepeatSeconds=>DurationSeconds+ReactivationDelaySeconds;
    public string RuleVersion=>"native-nullifier-input-v1";
    public bool ActivationInTransitSupported=>false;
    public CapacitorConsumer Consumer=>new(InstanceId,8117,CapacitorPerActivation,NaturalRepeatSeconds,CapacitorPerActivation/NaturalRepeatSeconds)
        {EffectDurationSeconds=DurationSeconds,ReactivationDelaySeconds=ReactivationDelaySeconds,TimingPolicy="natural_effect_end_plus_reactivation_delay"};
}
public static class EveNullifier
{
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        bool Number(string key,int n)=>effect.TryGetProperty(key,out var v)&&v.TryGetInt32(out var x)&&x==n;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=4117||!module.RequiredSkills.ContainsKey(3455)||module.Overheated
            ||effect.GetProperty("name").GetString()!="interdictionNullifierBonus"||!Number("_key",8117)||!Number("effectCategoryID",1)||!Number("durationAttributeID",3115)||!Number("dischargeAttributeID",6)
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isAssistance","isOffensive"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||!effect.TryGetProperty("isWarpSafe",out var safe)||safe.ValueKind!=JsonValueKind.True||new[]{"rangeAttributeID","falloffAttributeID"}.Any(k=>effect.TryGetProperty(k,out _))
            ||!effect.TryGetProperty("modifierInfo",out var modifiers)||modifiers.GetArrayLength()!=1
            ||Wire.Hash(modifiers[0])!=Wire.Hash(new EveWarpTargetRule("shipID","ItemModifier",3120,1538,-1).Metadata()))throw new EngineException("NULLIFIER_METADATA","Exact conventional nullifier source metadata required.");
        foreach(var (id,unit) in new (int,int?)[]{(6,114),(3115,101),(669,101),(3120,null)}){
            if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit||!module.Attributes.TryGetValue(id,out var v)||!double.IsFinite(v.Value)||v.Value<0
                ||id is 3115 or 669&&v.Value<=0||id==3120&&v.Value!=1)throw new EngineException("NULLIFIER_ATTRIBUTE","Explicit bounded duration, delay, cost and unit immunity bonus required.");
        }
        var ship=graph.Items.Single(i=>i.Id=="ship");var allowed=false;
        foreach(var (id,v) in module.Attributes){
            var d=graph.Definitions[id];var group=d.Name.StartsWith("canFitShipGroup",StringComparison.Ordinal);var type=d.Name.StartsWith("canFitShipType",StringComparison.Ordinal);if(!group&&!type)continue;
            if(d.UnitId!=(group?115:116)||!double.IsFinite(v.Value)||v.Value<=0||v.Value>int.MaxValue||v.Value!=Math.Truncate(v.Value))throw new EngineException("NULLIFIER_HULL","Explicit typed group/type fitting restrictions required.");
            if(v.Value==(group?ship.GroupId:ship.TypeId))allowed=true;
        }
        if(!allowed)throw new EngineException("NULLIFIER_HULL","Hull does not match the official nullifier group or type restriction.");
    }
    public static IReadOnlyList<DogmaModifier> Modifiers(DogmaItem module)=>[new(module.Id+".8117",module.Id,3120,"ship",1538,-1,false,8117)];
    public static EveNullifierProjection Project(DogmaEvaluator e,DogmaItem module,EveFitItem input){
        if(input.ChargeTypeId is not null||input.Overheated)throw new EngineException("NULLIFIER_INPUT","Unscripted cold nullifier required.");
        double Read(int id,int? unit){var t=e.Evaluate(module.Id,id);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Origin=="declared_dogma_default")throw new EngineException("NULLIFIER_ATTRIBUTE","Sourced fitted value required.");return t.Value;}
        if(Read(3120,null)!=1)throw new EngineException("NULLIFIER_ATTRIBUTE","Only the sourced unit immunity bonus is admitted.");
        var p=new EveNullifierProjection(input.Id,input.TypeId,input.Active,Read(6,114),Read(3115,101)/1000,Read(669,101)/1000);
        if(p.CapacitorPerActivation is <0 or >1e9||p.DurationSeconds<.001||p.ReactivationDelaySeconds<.001||p.NaturalRepeatSeconds>3600)throw new EngineException("NULLIFIER_ATTRIBUTE","Bounded duration, delay and cost required.");return p;
    }
}
