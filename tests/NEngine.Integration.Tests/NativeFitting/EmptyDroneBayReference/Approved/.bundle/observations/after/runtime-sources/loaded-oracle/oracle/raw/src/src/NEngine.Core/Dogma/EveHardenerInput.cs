using NEngine.Core.Data;
using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveHardenerInput(string ModuleId,int TypeId,int EffectId,string InactiveFitHash,string ActiveFitHash,
    CapacitorConsumer Activation,Dictionary<EffectChannel,double> Bonuses,IReadOnlyDictionary<string,DogmaTrace> ActiveInputs)
{
    public string RuleVersion=>"eve-conventional-hardener-input-v1";
    public bool FullCombatSupported=>false;
}
public static class EveHardenerAdapter
{
    public static bool Recognized(int effect)=>effect is 5230 or 5231;
    internal static EveHardenerInput Compile(SdeStore store,EveFitItem item,EveFitAnalysis baseline,EveFitAnalysis active)
    {
        foreach(var fit in new[]{baseline,active})
            if(!fit.StaticCoverageComplete||fit.Errors.Count!=0||fit.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")||fit.Defense is null||fit.Capacitor is null)
                throw new EngineException("EVE_HARDENER_FIT_NOT_READY","Covered resource-valid hardener fitting required.");
        var node="module."+item.Id;
        var selected=active.Coverage.Where(e=>e.SourceId==node&&Recognized(e.EffectId)&&e.Status=="applied_static").ToArray();
        if(!item.Online||item.Overheated||item.ChargeTypeId is not null||selected.Length!=1)
            throw new EngineException("EVE_HARDENER_SELECTION","One conventional online cold hardener without charges required.");
        var id=selected[0].EffectId;var shield=id==5230;var effect=store.Read("dogmaEffects",id);
        var raw=store.Read("typeDogma",item.TypeId);
        var defaults=raw.GetProperty("dogmaEffects").EnumerateArray().Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        bool Number(JsonElement obj,string key,int expected)=>obj.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out var n)&&n==expected;
        bool Text(JsonElement obj,string key,string expected)=>obj.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.String&&value.GetString()==expected;
        foreach(var attribute in new[]{6,73,984,985,986,987})
                if(raw.GetProperty("dogmaAttributes").EnumerateArray().Count(a=>Number(a,"attributeID",attribute)&&a.TryGetProperty("value",out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out var n)&&double.IsFinite(n))!=1)
                throw new EngineException("EVE_HARDENER_ATTRIBUTE","Explicit unique hardener timing, cost and four strength attributes required.");
        if(store.Read("types",item.TypeId).GetProperty("groupID").GetInt32()!=(shield?77:328)||defaults.Length!=1||defaults[0].GetProperty("effectID").GetInt32()!=id
            ||!Number(effect,"effectCategoryID",1)||!Number(effect,"durationAttributeID",73)||!Number(effect,"dischargeAttributeID",6)
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isOffensive","isAssistance"}.Any(k=>!effect.TryGetProperty(k,out var value)||value.ValueKind!=JsonValueKind.False)
            ||new[]{"rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("EVE_HARDENER_METADATA","Hardener activation metadata differs from admitted local periodic effects.");
        var channels=shield?new[]{EffectChannel.ShieldEm,EffectChannel.ShieldExplosive,EffectChannel.ShieldKinetic,EffectChannel.ShieldThermal}
            :new[]{EffectChannel.ArmorEm,EffectChannel.ArmorExplosive,EffectChannel.ArmorKinetic,EffectChannel.ArmorThermal};
        var first=shield?271:267;
        if(!effect.TryGetProperty("modifierInfo",out var info)||info.ValueKind!=JsonValueKind.Array)throw new EngineException("EVE_HARDENER_METADATA","Missing modifier definitions.");
        var modifiers=info.EnumerateArray().ToArray();
        if(modifiers.Length!=4)throw new EngineException("EVE_HARDENER_METADATA","Exactly four resonance modifiers required.");
        var bonuses=new Dictionary<EffectChannel,double>();
        for(var i=0;i<4;i++){
            var m=modifiers[i];
            if(!Text(m,"domain","shipID")||!Text(m,"func","ItemModifier")||!Number(m,"operation",6)
                ||!Number(m,"modifyingAttributeID",984+i)||!Number(m,"modifiedAttributeID",first+i))
                throw new EngineException("EVE_HARDENER_METADATA","Hardener modifier mapping or operation differs.");
            var trace=active.Attributes[node+"/"+(984+i)];
            // Attribute 986 is the pinned SDE's legacy Percentage unit 105; operation 6 still consumes raw percent.
            if(trace.UnitId!=(i==2?105:124)||!double.IsFinite(trace.Value)||trace.Value is < -100 or >0)throw new EngineException("EVE_HARDENER_BONUS","Explicit nonpositive resistance percent with the pinned attribute unit required.");
            bonuses.Add(channels[i],trace.Value);
        }
        EveWeaponBatteryAdapter.RequireFixedAttributes(baseline,active,"EVE_HARDENER_DYNAMIC_UNSUPPORTED",Enumerable.Range(first,4).Select(i=>"ship/"+i).ToHashSet());
        var activation=active.Capacitor!.Consumers.Single(c=>c.InstanceId==item.Id);
        if(activation.EffectId!=id||activation.CycleSeconds is <.001 or >3600||activation.CapacitorPerCycle is <0 or >1e9)
            throw new EngineException("EVE_HARDENER_ACTIVATION","Hardener activation differs from validated source.");
        return new(item.Id,item.TypeId,id,baseline.FitHash,active.FitHash,activation,bonuses,active.Attributes);
    }
}
