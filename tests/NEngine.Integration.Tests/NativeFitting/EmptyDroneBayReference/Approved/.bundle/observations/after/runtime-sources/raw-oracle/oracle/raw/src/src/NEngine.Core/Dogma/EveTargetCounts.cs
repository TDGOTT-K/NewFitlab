using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveTargetCounts
{
    public const int CharacterTypeId=1373;
    public static DogmaValue CharacterBase(SdeStore store,DogmaGraph graph){
        if(!graph.Definitions.TryGetValue(192,out var definition)||definition.UnitId is not null||store.Read("types",CharacterTypeId).GetProperty("groupID").GetInt32()!=1)
            throw new EngineException("EVE_TARGET_COUNT_CHARACTER","Pinned generic character type and target count definition required.");
        var rows=SdeCompiler.Array(store.Read("typeDogma",CharacterTypeId),"dogmaAttributes").Where(a=>SdeCompiler.Integer(a,"attributeID")==192).ToArray();
        if(rows.Length!=1)throw new EngineException("EVE_TARGET_COUNT_CHARACTER","Explicit generic character target count required.");
        return new(TargetCounts.Count(rows[0].GetProperty("value").GetDouble()),"sde_character_type_1373/192");
    }
    public static TargetCountLimits Project(DogmaEvaluator evaluator){
        evaluator.Evaluate("pilot",192);evaluator.Evaluate("ship",192);return TargetCounts.Native(evaluator.Traces());
    }
}
