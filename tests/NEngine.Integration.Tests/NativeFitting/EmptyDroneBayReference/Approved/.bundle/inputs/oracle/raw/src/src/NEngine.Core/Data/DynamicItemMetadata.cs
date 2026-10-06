using System.Text.Json;

namespace NEngine.Core.Data;

public static class DynamicItemMetadata
{
    public const string RuleVersion="official-mutaplasmid-bounds-v1";
    public static void Validate(JsonElement row,Action<string,int> reference){
        reference("types",SdeCompiler.Integer(row,"_key"));
        if(!row.TryGetProperty("attributeIDs",out var attributes)||attributes.ValueKind!=JsonValueKind.Array||attributes.GetArrayLength() is <1 or >128
            ||!row.TryGetProperty("inputOutputMapping",out var mappings)||mappings.ValueKind!=JsonValueKind.Array||mappings.GetArrayLength() is <1 or >128)
            throw new EngineException("SDE_MUTATION_METADATA","Bounded attribute ranges and explicit input/output mappings required.");
        var ids=new HashSet<int>();
        foreach(var a in attributes.EnumerateArray()){
            var id=SdeCompiler.Integer(a,"_key");reference("dogmaAttributes",id);
            if(!ids.Add(id)||!a.TryGetProperty("min",out var lower)||!lower.TryGetDouble(out var min)||!a.TryGetProperty("max",out var upper)||!upper.TryGetDouble(out var max)
                ||!double.IsFinite(min)||!double.IsFinite(max)||min is <0 or >1e6||max is <0 or >1e6||a.TryGetProperty("highIsGood",out var high)&&high.ValueKind is not (JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null))
                throw new EngineException("SDE_MUTATION_METADATA","Unique finite nonnegative multiplier ranges required.");
        }
        var inputs=new HashSet<int>();
        foreach(var mapping in mappings.EnumerateArray()){
            reference("types",SdeCompiler.Integer(mapping,"resultingType"));
            if(!mapping.TryGetProperty("applicableTypes",out var types)||types.ValueKind!=JsonValueKind.Array||types.GetArrayLength() is <1 or >10000)
                throw new EngineException("SDE_MUTATION_METADATA","Bounded nonempty input types required.");
            foreach(var t in types.EnumerateArray()){
                if(!t.TryGetInt32(out var id)||!inputs.Add(id))throw new EngineException("SDE_MUTATION_METADATA","Each input type must map unambiguously to one output.");
                reference("types",id);
            }
        }
    }
}
