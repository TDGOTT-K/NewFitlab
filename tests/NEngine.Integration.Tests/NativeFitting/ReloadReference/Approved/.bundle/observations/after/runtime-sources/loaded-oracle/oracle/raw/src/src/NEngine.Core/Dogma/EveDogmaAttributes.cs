using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveDogmaAttributes
{
    public static Dictionary<int,DogmaAttribute> Load(SdeStore store)=>store.Records("dogmaAttributes")
        .ToDictionary(r=>SdeCompiler.Integer(r,"_key"),r=>new DogmaAttribute(
            SdeCompiler.Integer(r,"_key"),r.GetProperty("name").GetString()!,
            r.TryGetProperty("unitID",out var unit)?unit.GetInt32():null,
            r.TryGetProperty("defaultValue",out var value)?value.GetDouble():null,r.GetProperty("stackable").GetBoolean()){
                MinAttributeId=r.TryGetProperty("minAttributeID",out var minimum)?minimum.GetInt32():null,
                MaxAttributeId=r.TryGetProperty("maxAttributeID",out var maximum)?maximum.GetInt32():null});
}
