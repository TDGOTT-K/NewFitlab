using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace NEngine.Admission.EveStaticData;

internal sealed class EveDataException(EveStaticDataError error) : Exception(error.Detail)
{
    internal EveStaticDataError Error { get; } = error;
}

internal sealed class EveDataJson(JsonElement value, string path, int line = 0, int? id = null, string prefix = "")
{
    internal JsonElement Value { get; } = value;
    internal EveDataJson Child(JsonElement child, string field) => new(child, path, line, id, Field(field));
    private string Field(string field) => prefix.Length == 0 ? field : prefix + "." + field;
    [DoesNotReturn]
    internal void Fail(EveStaticDataFailure category, string field, string detail,
        EveStaticRecordSource? other = null)
        => throw new EveDataException(new(category, path, line, Field(field), id, detail, other));
    internal JsonElement Required(string field)
    {
        if (Value.ValueKind != JsonValueKind.Object || !Value.TryGetProperty(field, out var result))
            Fail(EveStaticDataFailure.Schema, field, "Required object field is missing.");
        return Value.GetProperty(field);
    }
    internal bool Has(string field) => Value.TryGetProperty(field, out _);
    internal string Text(string field)
    {
        var v = Required(field);
        if (v.ValueKind != JsonValueKind.String) Fail(EveStaticDataFailure.Schema, field, "Expected string.");
        return v.GetString()!;
    }
    internal int Integer(string field, bool signed = false)
    {
        var v = Required(field);
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || (!signed && n < 0))
            Fail(EveStaticDataFailure.Schema, field, "Expected Int32" + (signed ? "." : " >= 0."));
        return v.GetInt32();
    }
    internal int? OptionalId(string field) => Has(field) ? Integer(field) : null;
    internal bool Boolean(string field)
    {
        var v = Required(field);
        if (v.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            Fail(EveStaticDataFailure.Schema, field, "Expected bool.");
        return v.GetBoolean();
    }
    internal double Number(string field)
    {
        var v = Required(field);
        if (v.ValueKind != JsonValueKind.Number) Fail(EveStaticDataFailure.Schema, field, "Expected number.");
        if (!v.TryGetDouble(out var n) || !double.IsFinite(n))
            Fail(EveStaticDataFailure.NonFinite, field, "Expected finite binary64 value.");
        return v.GetDouble();
    }
    internal double? OptionalNumber(string field) => Has(field) ? Number(field) : null;
    internal JsonElement Object(string field)
    {
        var v = Required(field);
        if (v.ValueKind != JsonValueKind.Object) Fail(EveStaticDataFailure.Schema, field, "Expected object.");
        return v;
    }
    internal JsonElement Localized(string field)
    {
        var v = Object(field);
        foreach (var p in v.EnumerateObject())
            if (p.Value.ValueKind != JsonValueKind.String)
                Fail(EveStaticDataFailure.Schema, field + "." + p.Name, "Expected localized string.");
        return v;
    }
    internal IEnumerable<EveDataJson> Array(string field, bool required = false)
    {
        if (!Has(field) && !required) yield break;
        var v = Required(field);
        if (v.ValueKind != JsonValueKind.Array) Fail(EveStaticDataFailure.Schema, field, "Expected array.");
        var i = 0;
        foreach (var item in v.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                Fail(EveStaticDataFailure.Schema, $"{field}[{i}]", "Expected object element.");
            yield return Child(item, $"{field}[{i++}]");
        }
    }
    internal static JsonElement Parse(ReadOnlyMemory<byte> bytes, string path, int line = 0)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes, new() { MaxDepth = 64 });
            var root = document.RootElement;
            int? id = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("_key", out var key)
                && key.ValueKind == JsonValueKind.Number && key.TryGetInt32(out var n) ? n : null;
            var reader = new EveDataJson(root, path, line, id);
            if (root.ValueKind != JsonValueKind.Object)
                reader.Fail(EveStaticDataFailure.Schema, "", "Expected record object.");
            reader.Validate(root, "");
            return root.Clone();
        }
        catch (JsonException ex)
        {
            throw new EveDataException(new(EveStaticDataFailure.Json, path, line, ex.Path ?? "", null, ex.Message));
        }
    }
    private void Validate(JsonElement v, string field)
    {
        if (v.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in v.EnumerateObject())
            {
                var next = field.Length == 0 ? p.Name : field + "." + p.Name;
                if (!seen.Add(p.Name)) Fail(EveStaticDataFailure.DuplicateField, next, "Duplicate JSON field.");
                Validate(p.Value, next);
            }
        }
        else if (v.ValueKind == JsonValueKind.Array)
        {
            var i = 0;
            foreach (var item in v.EnumerateArray()) Validate(item, $"{field}[{i++}]");
        }
        else if (v.ValueKind == JsonValueKind.Number && (!v.TryGetDouble(out var n) || !double.IsFinite(n)))
            Fail(EveStaticDataFailure.NonFinite, field, "Non-finite JSON number.");
    }
}
