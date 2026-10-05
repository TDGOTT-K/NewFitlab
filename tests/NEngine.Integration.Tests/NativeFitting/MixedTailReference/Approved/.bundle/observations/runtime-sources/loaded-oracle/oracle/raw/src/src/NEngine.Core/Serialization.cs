using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public static class Wire
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new CanonicalIntegerDictionary() },
        MaxDepth = 64
    };
    public static T Read<T>(string path) => Parse<T>(File.ReadAllText(path));
    public static T Parse<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)
        ?? throw new EngineException("EMPTY_DOCUMENT", "JSON document must not be null.");
    public static string Encode<T>(T value) => JsonSerializer.Serialize(value, Json);
    public static T Clone<T>(T value) => Parse<T>(Encode(value));
    public static void Write<T>(string path, T value)
    {
        var resolved = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(resolved)!);
        var temp = resolved + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, Encode(value), new UTF8Encoding(false));
            File.Move(temp, resolved, true);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    public static string Hash<T>(T value)
    {
        using var document = JsonDocument.Parse(Encode(value),new JsonDocumentOptions{AllowDuplicateProperties=false,MaxDepth=64});
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream)) Canonical(writer, document.RootElement);
        return Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
    }
    private static void Canonical(Utf8JsonWriter w, JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            w.WriteStartObject();
            foreach (var property in e.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            { w.WritePropertyName(property.Name); Canonical(w, property.Value); }
            w.WriteEndObject();
        }
        else if (e.ValueKind == JsonValueKind.Array)
        { w.WriteStartArray(); foreach (var item in e.EnumerateArray()) Canonical(w, item); w.WriteEndArray(); }
        else e.WriteTo(w);
    }
}
