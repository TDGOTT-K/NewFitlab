using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal sealed class EveFitInputException(EveFitInstanceError error) : Exception(error.Detail)
{
    internal EveFitInstanceError Error { get; } = error;
}

internal sealed class EveFitJson(JsonElement value, string path)
{
    internal JsonElement Value { get; } = value;
    internal string Path { get; } = path;
    internal string At(string field) => Path + "/" + field.Replace("~", "~0").Replace("/", "~1");
    [DoesNotReturn]
    internal static void Fail(EveFitInstanceFailure category, string path, string detail,
        EveStaticRecord? source = null) => throw new EveFitInputException(new(category, path, detail, source));
    internal bool Has(string field) => Value.TryGetProperty(field, out _);
    internal JsonElement Required(string field)
    {
        if (!Has(field)) Fail(EveFitInstanceFailure.Structure, At(field), "Required field missing.");
        return Value.GetProperty(field);
    }
    internal EveFitJson Object(string field)
    {
        var child = Required(field);
        if (child.ValueKind != JsonValueKind.Object)
            Fail(EveFitInstanceFailure.Structure, At(field), "Expected object.");
        return new(child, At(field));
    }
    internal string Text(string field)
    {
        var child = Required(field);
        if (child.ValueKind != JsonValueKind.String)
            Fail(EveFitInstanceFailure.Structure, At(field), "Expected string.");
        return child.GetString()!;
    }
    internal string? OptionalText(string field) => !Has(field) || Required(field).ValueKind == JsonValueKind.Null
        ? null : Text(field);
    internal int Integer(string field, int? fallback = null)
    {
        if (!Has(field) && fallback.HasValue) return fallback.Value;
        var child = Required(field);
        if (child.ValueKind != JsonValueKind.Number || !child.TryGetInt32(out _))
            Fail(EveFitInstanceFailure.Structure, At(field), "Expected Int32.");
        return child.GetInt32();
    }
    internal bool Boolean(string field, bool fallback)
    {
        if (!Has(field)) return fallback;
        var child = Required(field);
        if (child.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            Fail(EveFitInstanceFailure.Structure, At(field), "Expected boolean.");
        return child.GetBoolean();
    }
    internal IEnumerable<EveFitJson> Array(string field, int maximum)
    {
        if (!Has(field)) yield break;
        var child = Required(field);
        if (child.ValueKind != JsonValueKind.Array)
            Fail(EveFitInstanceFailure.Structure, At(field), "Expected non-null array.");
        if (child.GetArrayLength() > maximum)
            Fail(EveFitInstanceFailure.Budget, At(field), "Collection budget exceeded.");
        var index = 0;
        foreach (var item in child.EnumerateArray()) yield return new(item, At(field) + "/" + index++);
    }
    internal void Fields(params string[] known)
    {
        if (Value.ValueKind != JsonValueKind.Object)
            Fail(EveFitInstanceFailure.Structure, Path, "Expected object.");
        foreach (var field in Value.EnumerateObject())
            if (!known.Contains(field.Name, StringComparer.Ordinal))
                Fail(EveFitInstanceFailure.Capability, At(field.Name), "Input field is not supported.");
    }
    internal static void Validate(JsonElement value, string path)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var fields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in value.EnumerateObject())
            {
                var next = new EveFitJson(value, path).At(field.Name);
                if (!fields.Add(field.Name)) Fail(EveFitInstanceFailure.Structure, next, "Duplicate field.");
                Validate(field.Value, next);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray()) Validate(item, path + "/" + index++);
        }
        else if (value.ValueKind == JsonValueKind.Number && (!value.TryGetDouble(out var n) || !double.IsFinite(n)))
            Fail(EveFitInstanceFailure.Structure, path, "Non-finite number.");
    }
}
