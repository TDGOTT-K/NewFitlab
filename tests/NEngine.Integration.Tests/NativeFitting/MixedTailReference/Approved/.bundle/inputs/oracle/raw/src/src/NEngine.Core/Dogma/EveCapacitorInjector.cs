using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCapacitorInjectorProjection(string InstanceId,int TypeId,int ChargeTypeId,bool Active,double AmountGj,
    double CycleSeconds,int MagazineCharges,double ReloadSeconds,IReadOnlyDictionary<string,DogmaTrace> Inputs)
{
    public string RuleVersion=>"fitted-capacitor-injector-v1";
    public string Scope=>"one_charge_per_activation_no_unlimited_supply_or_sustainable_injection_rate_assumed";
}
public static class EveCapacitorInjector
{
    public static void Validate(DogmaItem module,JsonElement effect){
        if(module.CategoryId!=7||module.GroupId!=76||effect.GetProperty("_key").GetInt32()!=48||effect.GetProperty("name").GetString()!="powerBooster"
            ||SdeCompiler.Integer(effect,"effectCategoryID")!=1||SdeCompiler.Integer(effect,"durationAttributeID")!=73
            ||effect.TryGetProperty("dischargeAttributeID",out _)||effect.TryGetProperty("modifierInfo",out _))
            throw new EngineException("EVE_CAP_INJECTOR_METADATA","Pinned capacitor booster activation metadata required.");
    }
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        Validate(module,store.Read("dogmaEffects",48));
        if(charge.CategoryId!=8||charge.GroupId!=87||!module.Attributes.TryGetValue(604,out var group)||group.Value!=87)
            throw new EngineException("EVE_CAP_INJECTOR_CHARGE","Capacitor booster charge group required.");
        if(!module.Attributes.TryGetValue(38,out var capacity)||!charge.Attributes.TryGetValue(161,out var volume))
            throw new EngineException("EVE_CAP_INJECTOR_VOLUME","Explicit module/charge volumes required.");
        _=EveReload.MagazineCharges(capacity.Value,volume.Value);
    }
    public static EveCapacitorInjectorProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input){
        return Project(input,(node,attribute)=>evaluator.Evaluate(node,attribute));
    }
    public static EveCapacitorInjectorProjection Project(EveFitItem input,Func<string,int,DogmaTrace> read){
        var moduleId="module."+input.Id;
        var traces=new Dictionary<string,DogmaTrace>();
        double Read(string node,int attribute,int? unit){var t=read(node,attribute);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0||t.Origin=="declared_dogma_default")throw new EngineException("EVE_CAP_INJECTOR_ATTRIBUTE",t.Key);
            traces.Add(t.Key,t);return t.Value;}
        var amount=Read("charge."+input.Id,67,114);var cycle=Read(moduleId,73,101)/1000;var reload=Read(moduleId,1795,101)/1000;
        var count=EveReload.MagazineCharges(Read(moduleId,38,9),Read("charge."+input.Id,161,9));
        if(Read(moduleId,56,null)!=1||amount<=0||cycle<=0||reload<=0)throw new EngineException("EVE_CAP_INJECTOR_ATTRIBUTE","Positive amount/timing and one consumed charge required.");
        return new(input.Id,input.TypeId,input.ChargeTypeId!.Value,input.Active,amount,cycle,count,reload,traces);
    }
}
