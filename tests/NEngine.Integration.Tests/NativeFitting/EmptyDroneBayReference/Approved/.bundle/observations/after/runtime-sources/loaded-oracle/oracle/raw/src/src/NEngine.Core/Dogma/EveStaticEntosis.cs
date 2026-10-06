using System.Text.Json;

namespace NEngine.Core.Dogma;

/// <summary>Verified local inputs and self sensors; no Entosis target, payment or remote-assistance policy.</summary>
public static class EveStaticEntosis
{
    internal static readonly int[] LocalAttributes=[6,54,73,713,714,2033];
    internal static void ValidateSensors(DogmaGraph graph,DogmaItem source,JsonElement effect){
        Validate(graph,source,effect);
        foreach(var mapping in EveLocalSensorBoost.Mappings.Where(m=>m.Source is >=1027 and <=1030))
            if(!source.Attributes.TryGetValue(mapping.Source,out var value)||!double.IsFinite(value.Value)||value.Value< -100
                ||!graph.Definitions.TryGetValue(mapping.Source,out var definition)||definition.UnitId!=105
                ||!graph.Definitions.TryGetValue(mapping.Target,out var target)||target.UnitId!=120)
                throw new EngineException("STATIC_ENTOSIS_SENSOR_ATTRIBUTE","Explicit dimensioned Entosis sensor percentage and receiver definition required.");
    }
    internal static IEnumerable<DogmaModifier> SensorModifiers(DogmaItem source)=>
        EveLocalSensorBoost.Mappings.Where(m=>m.Source is >=1027 and <=1030).Select(m=>
            new DogmaModifier(source.Id+".6063.sensor."+m.Target,source.Id,m.Source,"ship",m.Target,6,true,6063));
    public static void Validate(DogmaGraph graph,DogmaItem source,JsonElement effect)
    {
        try{
            if(source.CategoryId!=7||source.GroupId!=1313||source.Overheated||source.OtherId is not null
                ||effect.GetProperty("_key").GetInt32()!=6063||effect.GetProperty("name").GetString()!="entosisLink"
                ||effect.GetProperty("guid").GetString()!="effects.EntosisBeam"||effect.GetProperty("effectCategoryID").GetInt32()!=2
                ||effect.GetProperty("durationAttributeID").GetInt32()!=73||effect.GetProperty("dischargeAttributeID").GetInt32()!=6
                ||effect.GetProperty("rangeAttributeID").GetInt32()!=54||effect.TryGetProperty("modifierInfo",out _)
                ||new[]{"disallowAutoRepeat","isAssistance","isOffensive","isWarpSafe","electronicChance","propulsionChance","rangeChance"}.Any(k=>effect.GetProperty(k).GetBoolean()))
                throw new EngineException("STATIC_ENTOSIS_SOURCE","Reviewed cold uncharged Entosis source signature required.");
            foreach(var (id,unit) in new[]{(6,114),(54,1),(73,101),(713,116),(714,138),(2033,11)}){
                if(!source.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value)||value.Value<0
                    ||id is 73 or 713&&value.Value==0||id is 713 or 714&&(value.Value>int.MaxValue||value.Value!=Math.Truncate(value.Value))
                    ||!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit)
                    throw new EngineException("STATIC_ENTOSIS_ATTRIBUTE","Explicit finite dimensioned local input required: "+id);
            }
        }catch(Exception e)when(e is KeyNotFoundException or InvalidOperationException or FormatException){
            throw new EngineException("STATIC_ENTOSIS_SOURCE","Incomplete Entosis source signature.");
        }
    }
}
