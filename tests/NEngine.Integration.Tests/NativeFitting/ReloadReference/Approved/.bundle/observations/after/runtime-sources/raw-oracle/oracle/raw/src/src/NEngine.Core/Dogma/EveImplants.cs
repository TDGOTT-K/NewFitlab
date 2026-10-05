using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveFitImplant
{
    public required string Id { get; init; }
    public int TypeId { get; init; }
}
public sealed record EveImplantProjection(string InstanceId,int TypeId,int Slot);

public static class EveImplants
{
    public static int Slot(DogmaGraph graph,DogmaItem item)
    {
        if(item.CategoryId!=20||!item.Attributes.TryGetValue(331,out var slot)||slot.Value is <1 or >10||slot.Value!=Math.Truncate(slot.Value)
            ||!graph.Definitions.TryGetValue(331,out var definition)||definition.UnitId!=136
            ||item.Attributes.TryGetValue(1087,out var booster)&&booster.Value!=0)
            throw new EngineException("EVE_IMPLANT_CATEGORY","A permanent implant with an explicit official slot 1..10 is required; boosters are separate.");
        return checked((int)slot.Value);
    }
    public static (string Status,string Reason)? NonCombatEffect(JsonElement effect)
    {
        var id=effect.GetProperty("_key").GetInt32();
        (int Source,int Target,int Operation,int? Group) expected=id switch{
            302=>(175,164,2,null),304=>(177,166,2,null),306=>(176,165,2,null),308=>(179,168,2,null),310=>(178,167,2,null),
            1244=>(447,445,2,null),1262=>(447,803,0,(int?)300),_=>(0,0,0,(int?)null)};
        if(expected.Source==0)return null;
        var modifiers=effect.TryGetProperty("modifierInfo",out var info)&&info.ValueKind==JsonValueKind.Array?info.EnumerateArray().ToArray():[];
        static bool TextIs(JsonElement m,string key,string value)=>m.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.String&&p.GetString()==value;
        static bool NumberIs(JsonElement m,string key,int value)=>m.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.Number&&p.TryGetInt32(out var number)&&number==value;
        bool Matches(JsonElement m)=>m.ValueKind==JsonValueKind.Object&&TextIs(m,"domain","charID")
            &&TextIs(m,"func",expected.Group is null?"ItemModifier":"LocationGroupModifier")
            &&NumberIs(m,"modifyingAttributeID",expected.Source)&&NumberIs(m,"modifiedAttributeID",expected.Target)
            &&NumberIs(m,"operation",expected.Operation)
            &&(expected.Group is null?!m.TryGetProperty("groupID",out _):NumberIs(m,"groupID",expected.Group.Value))
            &&m.EnumerateObject().All(p=>p.Name is "domain" or "func" or "modifyingAttributeID" or "modifiedAttributeID" or "operation" or "groupID");
        if(!NumberIs(effect,"effectCategoryID",0)||modifiers.Length!=1||!Matches(modifiers[0]))
            return ("unsupported_static","IMPLANT_NONCOMBAT_EFFECT_METADATA_CHANGED");
        return ("outside_static_projection",id is 1244 or 1262?"Legacy smuggling mechanics are outside combat fitting metrics.":"Training attributes do not change the explicitly supplied trained skill levels; learning progression is outside this projection.");
    }
}
