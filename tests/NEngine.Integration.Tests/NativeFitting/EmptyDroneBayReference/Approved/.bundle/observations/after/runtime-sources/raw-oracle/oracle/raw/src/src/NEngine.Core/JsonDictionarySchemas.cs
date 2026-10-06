using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace NEngine.Core;

/// <summary>Preserve per-property string dictionary nullability that the JSON exporter erases from generic types.</summary>
public static class JsonDictionarySchemas
{
    public static void Apply(JsonTypeInfo type,JsonNode node){
        if(node is not JsonObject schema||schema["properties"] is not JsonObject properties)return;
        foreach(var property in type.Properties){
            var t=property.PropertyType;
            if(!properties.ContainsKey(property.Name)||property.AttributeProvider is not PropertyInfo member||!t.IsGenericType)continue;
            var definition=t.GetGenericTypeDefinition();var args=t.GetGenericArguments();
            if(definition!=typeof(Dictionary<,>)&&definition!=typeof(IDictionary<,>)&&definition!=typeof(IReadOnlyDictionary<,>))continue;
            if(args[0]!=typeof(string)||args[1]!=typeof(string))continue;
            var info=new NullabilityInfoContext().Create(member);var value=info.GenericTypeArguments[1].ReadState;
            if(value==NullabilityState.Unknown||info.ReadState==NullabilityState.Unknown)continue;
            // Replace both nullable and non-nullable map nodes: shared CLR-type $refs otherwise alias
            // properties with different C# annotations. Do not change unrelated scalar or numeric maps.
            properties[property.Name]=new JsonObject{
                ["type"]=info.ReadState==NullabilityState.Nullable?new JsonArray("object","null"):JsonValue.Create("object"),
                ["additionalProperties"]=new JsonObject{["type"]=value==NullabilityState.Nullable?new JsonArray("string","null"):JsonValue.Create("string")}};
        }
    }
}
