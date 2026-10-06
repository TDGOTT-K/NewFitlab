using System.Text.Json;
namespace NEngine.Core.Dogma;

/// <summary>Active paper defense during a single use; no sustained activation or burnout simulation.</summary>
public static class EveEmergencyHullEnergizer
{
    public const int EffectId=6484;
    public const string NonperiodicReason="CAPACITOR_SINGLE_USE_NO_STEADY_STATE";
    static readonly (int Source,int Target)[] Channels=[(974,113),(975,111),(976,109),(977,110)];
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        bool Number(string key,int expected)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=60||!module.RequiredSkills.ContainsKey(3394)
            ||!Number("_key",EffectId)||!effect.TryGetProperty("name",out var name)||name.GetString()!="emergencyHullEnergizer"
            ||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"isOffensive","isWarpSafe"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.True)
            ||new[]{"modifierInfo","rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("EMERGENCY_HULL_METADATA","Reviewed emergency hull energizer default self effect and activation signature required.");
        foreach(var (id,unit) in new[]{(6,114),(73,101),(974,108),(975,108),(976,108),(977,108)}){
            if(!module.Attributes.TryGetValue(id,out var v)||v.Origin=="declared_dogma_default"||!double.IsFinite(v.Value)
                ||(id>=974?v.Value is <0 or >1:id==73?v.Value<=0:v.Value<0)
                ||!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit)
                throw new EngineException("EMERGENCY_HULL_ATTRIBUTE","Explicit finite source with correct unit required: "+module.Id+"/"+id);
        }
        if(!module.Attributes.TryGetValue(1014,out var repeat)||repeat.Origin=="declared_dogma_default"||repeat.Value!=1)
            throw new EngineException("EMERGENCY_HULL_REPEAT","Explicit nonrepeating source required; source description further specifies burnout after one use.");
        foreach(var (_,target) in Channels)if(!graph.Definitions.TryGetValue(target,out var d)||d.UnitId!=108||d.Stackable)
            throw new EngineException("EMERGENCY_HULL_RECEIVER","Sourced hull resonance receiver and stacking metadata required.");
    }
    public static IEnumerable<DogmaModifier> Modifiers(string source)=>Channels.Select(c=>new DogmaModifier(source+".emergencyHull."+c.Target,source,c.Source,"ship",c.Target,4,true,EffectId,"postMul"));
}
