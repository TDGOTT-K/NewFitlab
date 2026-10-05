using System.Text.Json;
namespace NEngine.Core.Dogma;

/// <summary>Supercarrier area-projector source parameters, not target or fuel lifecycle.</summary>
public static class EveBurstProjector
{
    public const string TimingPolicy="burst_projector_nominal_activation_cycle_excluding_fuel_warning_and_recipient_lifecycle_v1";
    public static bool Recognized(int effect)=>effect is 6476 or 6477 or 6478 or 6479 or 6481 or 6482 or 6513;
    public static int DurationAttribute(int effect)=>effect switch{6476 or 6477 or 6482=>73,6478=>2400,6479=>2397,6481=>2399,6513=>2398,_=>throw new EngineException("BURST_PROJECTOR_EFFECT","Unreviewed effect.")};
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect){
        var id=effect.GetProperty("_key").GetInt32();var duration=DurationAttribute(id);
        var name=id switch{6476=>"doomsdayAOEWeb",6477=>"doomsdayAOENeut",6478=>"doomsdayAOEPaint",6479=>"doomsdayAOETrack",6481=>"doomsdayAOEDamp",6482=>"doomsdayAOEBubble",_=>"doomsdayAOEECM"};
        bool Number(string k,int expected)=>effect.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        if(module.CategoryId!=7||module.GroupId!=842||!module.RequiredSkills.ContainsKey(27911)||effect.GetProperty("name").GetString()!=name
            ||!Number("effectCategoryID",1)||!Number("durationAttributeID",duration)||!Number("dischargeAttributeID",6)
            ||(id==6513?!Number("resistanceAttributeID",2253):effect.TryGetProperty("resistanceAttributeID",out _))
            ||new[]{"isOffensive","isWarpSafe"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.True)
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"modifierInfo","rangeAttributeID","falloffAttributeID","distribution","fittingUsageChanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("BURST_PROJECTOR_METADATA","Reviewed supercarrier group, required skill and complete source signature required.");
        double Read(int attribute,int? unit){
            if(!module.Attributes.TryGetValue(attribute,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)
                ||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=unit)
                throw new EngineException("BURST_PROJECTOR_ATTRIBUTE","Explicit dimensioned source parameter required: "+module.Id+"/"+attribute);
            return value.Value;
        }
        foreach(var (attribute,unit) in new (int,int?)[]{(6,114),(duration,101),(54,1),(2262,101),(2279,1),(2281,1)}){
            var value=Read(attribute,unit);if(value<0||attribute==duration&&value==0)throw new EngineException("BURST_PROJECTOR_VALUE","Nonnegative inputs and positive activation cycle required.");
        }
        if(id!=6477&&Read(2280,101)<=0)throw new EngineException("BURST_PROJECTOR_DURATION","Explicit positive effect-duration parameter required; neut has no such duration.");
        var fuel=Read(713,116);var quantity=Read(714,138);
        if(fuel<1||fuel>int.MaxValue||fuel!=Math.Truncate(fuel)||quantity<1||quantity>1e9||quantity!=Math.Truncate(quantity))throw new EngineException("BURST_PROJECTOR_FUEL","Explicit integral fuel type and quantity required.");
        foreach(var (attribute,value) in new[]{(1014,1d),(2269,1),(2429,4),(2430,0)})
            if(!module.Attributes.TryGetValue(attribute,out var v)||v.Origin=="declared_dogma_default"||v.Value!=value)throw new EngineException("BURST_PROJECTOR_GEOMETRY","Reviewed nonrepeating point sphere source flags required.");
        var resistance=id switch{6476=>2115,6477=>2045,6478=>2114,6479=>2113,6481=>2112,6513=>2253,_=>0};
        if(resistance!=0&&Read(2138,119)!=resistance)throw new EngineException("BURST_PROJECTOR_RESISTANCE","Reviewed receiver reference required; not a target multiplier.");
        var parameters=id switch{
            6476=>new (int,int?)[]{(20,124)},6477=>[(97,114)],6478=>[(554,124)],6479=>[(349,105),(351,105),(767,105),(547,105),(596,121),(847,105),(848,105)],6481=>[(309,105),(566,105)],6513=>[(238,null),(239,null),(240,null),(241,null)],_=>[]};
        foreach(var (attribute,unit) in parameters){var value=Read(attribute,unit);
            if(id is 6476 or 6481||id==6479&&attribute!=848){if(value is < -100 or >0)throw new EngineException("BURST_PROJECTOR_VALUE","Expected bounded negative percentage.");}
            else if(value<0)throw new EngineException("BURST_PROJECTOR_VALUE","Expected nonnegative source magnitude.");
        }
    }
    public static CapacitorConsumer Consumer(string id,int effect,double cost,double seconds)=>new(id,effect,cost,seconds,AttributeEvaluator.Finite(cost/seconds)){TimingPolicy=TimingPolicy};
}
