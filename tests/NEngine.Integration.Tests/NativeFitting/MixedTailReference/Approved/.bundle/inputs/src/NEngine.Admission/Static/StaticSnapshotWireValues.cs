using System;
using System.Text.Json;

namespace NEngine.Admission.Static;

internal static partial class StaticSnapshotWire
{
    private static JsonElement RequiredProperty(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
            throw new JsonException(name + " is required.");
        return value;
    }

    private static string RequiredString(JsonElement parent, string name) =>
        StringValue(RequiredProperty(parent, name), name);

    private static string StringValue(JsonElement value, string location)
    {
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not string text)
            throw new JsonException(location + " must be a string.");
        return text;
    }

    private static int RequiredInt32(JsonElement parent, string name) =>
        Int32Value(RequiredProperty(parent, name), name);

    private static int DefaultInt32(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? Int32Value(value, name) : 0;

    private static int Int32Value(JsonElement value, string location)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
            throw new JsonException(location + " must be a 32-bit integer.");
        return result;
    }

    private static bool RequiredBoolean(JsonElement parent, string name) =>
        BooleanValue(RequiredProperty(parent, name), name);

    private static bool DefaultBoolean(JsonElement parent, string name, bool defaultValue = false) =>
        parent.TryGetProperty(name, out var value) ? BooleanValue(value, name) : defaultValue;

    private static bool BooleanValue(JsonElement value, string location)
    {
        if (value.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
            throw new JsonException(location + " must be a boolean.");
        return value.GetBoolean();
    }

    private static double RequiredDouble(JsonElement parent, string name) =>
        DoubleValue(RequiredProperty(parent, name), name);

    private static double DoubleValue(JsonElement value, string location)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var result)
            || !double.IsFinite(result))
            throw new JsonException(location + " must be a number.");
        return result;
    }

    private static string? NullableString(JsonElement parent, string name) =>
        !parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null
            ? null
            : StringValue(value, name);

    private static int? NullableInt(JsonElement parent, string name) =>
        !parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null
            ? null
            : Int32Value(value, name);

    private static double? NullableDouble(JsonElement parent, string name) =>
        !parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null
            ? null
            : DoubleValue(value, name);

    private static string RequiredHash(JsonElement parent, string name)
    {
        var value = RequiredString(parent, name);
        if (value.Length != 64)
            throw new JsonException(name + " must be a lower-case SHA-256.");
        foreach (var character in value)
            if (!((character >= '0' && character <= '9')
                || (character >= 'a' && character <= 'f')))
                throw new JsonException(name + " must be a lower-case SHA-256.");
        return value;
    }
}
