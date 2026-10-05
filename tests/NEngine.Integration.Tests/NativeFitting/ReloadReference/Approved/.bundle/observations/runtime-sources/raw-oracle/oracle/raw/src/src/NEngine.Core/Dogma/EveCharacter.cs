using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveCharacter
{
    public const int TypeId=EveTargetCounts.CharacterTypeId;
    public static DogmaValue Base(SdeStore store,DogmaGraph graph,int attribute){
        if(attribute is not (1267 or 1277 or 458)||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=(attribute==458?1:(int?)null)||store.Read("types",TypeId).GetProperty("groupID").GetInt32()!=1)
            throw new EngineException("EVE_CHARACTER_ATTRIBUTE","Pinned generic character and admitted attribute definition required.");
        var rows=SdeCompiler.Array(store.Read("typeDogma",TypeId),"dogmaAttributes").Where(a=>SdeCompiler.Integer(a,"attributeID")==attribute).ToArray();
        if(rows.Length!=1||!rows[0].GetProperty("value").TryGetDouble(out var value)||!double.IsFinite(value)||value<=0)throw new EngineException("EVE_CHARACTER_ATTRIBUTE","Explicit positive generic character attribute required.");
        return new(value,$"sde_character_type_{TypeId}/{attribute}");
    }
}
