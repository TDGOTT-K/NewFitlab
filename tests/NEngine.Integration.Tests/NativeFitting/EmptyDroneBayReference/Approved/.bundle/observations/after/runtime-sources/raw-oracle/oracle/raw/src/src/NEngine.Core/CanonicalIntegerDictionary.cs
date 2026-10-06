using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Core;

/// <summary>Integer-ID maps must not collapse distinct JSON names into the same semantic key.</summary>
internal sealed class CanonicalIntegerDictionary : JsonConverterFactory
{
    public override bool CanConvert(Type type)=>type.IsGenericType&&type.GetGenericTypeDefinition()==typeof(Dictionary<,>)&&type.GetGenericArguments()[0]==typeof(int);
    public override JsonConverter CreateConverter(Type type,JsonSerializerOptions options)=>(JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(type.GetGenericArguments()[1]))!;
    private sealed class Converter<TValue> : JsonConverter<Dictionary<int,TValue>>
    {
        public Converter(){}
        public override Dictionary<int,TValue> Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options){
            if(reader.TokenType!=JsonTokenType.StartObject)throw new JsonException("An object with canonical integer keys is required.");
            var result=new Dictionary<int,TValue>();
            while(reader.Read()){
                if(reader.TokenType==JsonTokenType.EndObject)return result;
                if(reader.TokenType!=JsonTokenType.PropertyName)throw new JsonException("Expected an integer property name.");
                var name=reader.GetString();
                if(!int.TryParse(name,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var key)||name!=key.ToString(CultureInfo.InvariantCulture))
                    throw new JsonException("Integer keys must use canonical decimal notation without leading zeros, whitespace or a plus sign.");
                if(result.ContainsKey(key))throw new JsonException("Duplicate integer key: "+name);
                if(!reader.Read())throw new JsonException("Missing integer-map value.");
                result.Add(key,JsonSerializer.Deserialize<TValue>(ref reader,options)!);
            }
            throw new JsonException("Unterminated integer-keyed object.");
        }
        public override void Write(Utf8JsonWriter writer,Dictionary<int,TValue> value,JsonSerializerOptions options){
            writer.WriteStartObject();
            foreach(var pair in value){writer.WritePropertyName(pair.Key.ToString(CultureInfo.InvariantCulture));JsonSerializer.Serialize(writer,pair.Value,options);}
            writer.WriteEndObject();
        }
    }
}
