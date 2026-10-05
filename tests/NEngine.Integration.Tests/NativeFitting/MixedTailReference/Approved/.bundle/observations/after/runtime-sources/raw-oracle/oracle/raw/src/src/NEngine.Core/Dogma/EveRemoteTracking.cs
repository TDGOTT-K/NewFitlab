using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>Remote tracking source parameters only; target modifiers and range application are not simulated here.</summary>
public static class EveRemoteTracking
{
    public const int EffectId=6428;
    public static readonly (EffectChannel Channel,int Attribute)[] Channels=[
        (EffectChannel.TurretTracking,767),(EffectChannel.TurretOptimal,351),(EffectChannel.TurretFalloff,349)];
    public static bool IsModule(SdeStore store,int typeId)=>SdeCompiler.Integer(store.Read("types",typeId),"groupID")==209;
    public static void Validate(DogmaGraph graph,DogmaItem node,JsonElement effect){
        bool Number(string key,int value)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==value;
        if(node.CategoryId!=7||node.GroupId!=209||!node.RequiredSkills.ContainsKey(3433)
            ||!Number("_key",EffectId)||effect.GetProperty("name").GetString()!="shipModuleRemoteTrackingComputer"
            ||!Number("effectCategoryID",2)||!Number("dischargeAttributeID",6)||!Number("durationAttributeID",73)||!Number("rangeAttributeID",54)
            ||!Number("falloffAttributeID",2044)||!Number("distribution",1)||!Number("resistanceAttributeID",2135)
            ||!effect.TryGetProperty("isAssistance",out var assistance)||assistance.ValueKind!=JsonValueKind.True
            ||new[]{"rangeChance","electronicChance","propulsionChance","isOffensive","isWarpSafe","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||effect.TryGetProperty("modifierInfo",out _)||effect.TryGetProperty("fittingUsageChanceAttributeID",out _))
            throw new EngineException("STATIC_REMOTE_TRACKING_METADATA","Remote tracking group, skill or complete activation signature differs from verified source.");
        foreach(var (attribute,unit) in new[]{(6,114),(73,101),(54,1),(2044,1),(349,105),(351,105),(767,105)}){
            if(!node.Attributes.TryGetValue(attribute,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)||value.Value<0||(attribute==73&&value.Value==0)
                ||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=unit)
                throw new EngineException("STATIC_REMOTE_TRACKING_ATTRIBUTE","Explicit finite remote tracking source parameter with correct unit required: "+node.Id+"/"+attribute);
        }
    }
}
