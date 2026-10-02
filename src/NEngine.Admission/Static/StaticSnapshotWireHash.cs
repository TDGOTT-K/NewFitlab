using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace NEngine.Admission.Static;

internal static partial class StaticSnapshotWire
{
    private static string TypedGraphHash(JsonElement graph)
    {
        using var normalized = new MemoryStream();
        using (var writer = new Utf8JsonWriter(normalized)) WriteGraph(writer, graph);
        using var document = JsonDocument.Parse(normalized.ToArray());
        using var canonical = new MemoryStream();
        using (var writer = new Utf8JsonWriter(canonical)) WriteCanonical(writer, document.RootElement);
        return Convert.ToHexStringLower(SHA256.HashData(canonical.ToArray()));
    }

    private static void WriteGraph(Utf8JsonWriter writer, JsonElement graph)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("definitions");
        WriteDefinitions(writer, RequiredProperty(graph, "definitions"));
        writer.WritePropertyName("items");
        WriteItems(writer, RequiredProperty(graph, "items"));
        writer.WritePropertyName("modifiers");
        WriteModifiers(writer, RequiredProperty(graph, "modifiers"));
        writer.WriteEndObject();
    }

    private static void WriteDefinitions(Utf8JsonWriter writer, JsonElement definitions)
    {
        RequireObject(definitions, "definitions");
        writer.WriteStartObject();
        foreach (var property in definitions.EnumerateObject())
        {
            var id = CanonicalInteger(property.Name, "definitions");
            writer.WritePropertyName(id.ToString(CultureInfo.InvariantCulture));
            var value = property.Value;
            RequireObject(value, "definition");
            writer.WriteStartObject();
            writer.WriteNumber("id", RequiredInt32(value, "id"));
            WriteNullableString(writer, "name", NullableString(value, "name"));
            WriteNullableInt(writer, "unitId", NullableInt(value, "unitId"));
            WriteNullableDouble(writer, "defaultValue", NullableDouble(value, "defaultValue"));
            writer.WriteBoolean("stackable", RequiredBoolean(value, "stackable"));
            WriteOptionalInt(writer, value, "minAttributeId");
            WriteOptionalInt(writer, value, "maxAttributeId");
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }

    private static void WriteItems(Utf8JsonWriter writer, JsonElement items)
    {
        if (items.ValueKind != JsonValueKind.Array) throw new JsonException("items must be an array.");
        writer.WriteStartArray();
        foreach (var item in items.EnumerateArray())
        {
            RequireObject(item, "item");
            writer.WriteStartObject();
            WriteString(writer, "id", RequiredString(item, "id"));
            writer.WriteNumber("typeId", RequiredInt32(item, "typeId"));
            writer.WriteNumber("groupId", RequiredInt32(item, "groupId"));
            writer.WriteNumber("categoryId", RequiredInt32(item, "categoryId"));
            WriteString(writer, "ownerId", RequiredString(item, "ownerId"));
            WriteString(writer, "shipId", RequiredString(item, "shipId"));
            WriteNullableString(writer, "locationId", NullableString(item, "locationId"));
            WriteNullableString(writer, "otherId", NullableString(item, "otherId"));
            writer.WriteBoolean("online", item.TryGetProperty("online", out var online)
                ? BooleanValue(online, "online") : true);
            writer.WriteBoolean("overheated", item.TryGetProperty("overheated", out var overheated)
                ? BooleanValue(overheated, "overheated") : false);
            writer.WritePropertyName("requiredSkills");
            WriteIntMap(writer, item, "requiredSkills");
            writer.WritePropertyName("attributes");
            WriteValues(writer, item, "attributes");
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteIntMap(Utf8JsonWriter writer, JsonElement parent, string name)
    {
        writer.WriteStartObject();
        if (parent.TryGetProperty(name, out var values))
        {
            RequireObject(values, name);
            foreach (var property in values.EnumerateObject())
            {
                var id = CanonicalInteger(property.Name, name);
                writer.WriteNumber(id.ToString(CultureInfo.InvariantCulture),
                    Int32Value(property.Value, name));
            }
        }
        writer.WriteEndObject();
    }

    private static void WriteValues(Utf8JsonWriter writer, JsonElement parent, string name)
    {
        writer.WriteStartObject();
        if (parent.TryGetProperty(name, out var values))
        {
            RequireObject(values, name);
            foreach (var property in values.EnumerateObject())
            {
                var id = CanonicalInteger(property.Name, name);
                writer.WritePropertyName(id.ToString(CultureInfo.InvariantCulture));
                RequireObject(property.Value, "attribute value");
                writer.WriteStartObject();
                writer.WriteNumber("value", RequiredDouble(property.Value, "value"));
                WriteNullableString(writer, "origin", NullableString(property.Value, "origin"));
                writer.WriteEndObject();
            }
        }
        writer.WriteEndObject();
    }

    private static void WriteModifiers(Utf8JsonWriter writer, JsonElement modifiers)
    {
        if (modifiers.ValueKind != JsonValueKind.Array)
            throw new JsonException("modifiers must be an array.");
        writer.WriteStartArray();
        foreach (var modifier in modifiers.EnumerateArray())
        {
            RequireObject(modifier, "modifier");
            writer.WriteStartObject();
            WriteString(writer, "id", RequiredString(modifier, "id"));
            WriteString(writer, "sourceId", RequiredString(modifier, "sourceId"));
            writer.WriteNumber("sourceAttribute", RequiredInt32(modifier, "sourceAttribute"));
            WriteString(writer, "targetId", RequiredString(modifier, "targetId"));
            writer.WriteNumber("targetAttribute", RequiredInt32(modifier, "targetAttribute"));
            writer.WriteNumber("operation", RequiredInt32(modifier, "operation"));
            writer.WriteBoolean("penaltyEligible", RequiredBoolean(modifier, "penaltyEligible"));
            writer.WriteNumber("effectId", RequiredInt32(modifier, "effectId"));
            WriteString(writer, "penaltyGroup", NullableString(modifier, "penaltyGroup") ?? "default");
            writer.WritePropertyName("formula");
            if (modifier.TryGetProperty("formula", out var formula) && formula.ValueKind != JsonValueKind.Null)
                WriteFormula(writer, formula);
            else
                writer.WriteNullValue();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteFormula(Utf8JsonWriter writer, JsonElement formula)
    {
        RequireObject(formula, "formula");
        writer.WriteStartObject();
        WriteString(writer, "operation", RequiredString(formula, "operation"));
        WriteNullableDouble(writer, "constant", NullableDouble(formula, "constant"));
        WriteNullableString(writer, "itemId", NullableString(formula, "itemId"));
        WriteNullableInt(writer, "attributeId", NullableInt(formula, "attributeId"));
        writer.WriteBoolean("requirePositive", formula.TryGetProperty("requirePositive", out var positive)
            ? BooleanValue(positive, "requirePositive") : false);
        writer.WritePropertyName("arguments");
        writer.WriteStartArray();
        if (formula.TryGetProperty("arguments", out var arguments))
        {
            if (arguments.ValueKind != JsonValueKind.Array)
                throw new JsonException("Formula arguments must be an array.");
            foreach (var argument in arguments.EnumerateArray())
            {
                if (argument.ValueKind == JsonValueKind.Null)
                    throw new JsonException("Null formula argument.");
                WriteFormula(writer, argument);
            }
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteString(Utf8JsonWriter writer, string name, string value) =>
        writer.WriteString(name, value);

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null) writer.WriteNull(name);
        else writer.WriteString(name, value);
    }

    private static void WriteNullableInt(Utf8JsonWriter writer, string name, int? value)
    {
        if (value is int number) writer.WriteNumber(name, number);
        else writer.WriteNull(name);
    }

    private static void WriteOptionalInt(Utf8JsonWriter writer, JsonElement parent, string name)
    {
        if (parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null)
            writer.WriteNumber(name, Int32Value(value, name));
    }

    private static void WriteNullableDouble(Utf8JsonWriter writer, string name, double? value)
    {
        if (value is double number) writer.WriteNumber(name, number);
        else writer.WriteNull(name);
    }
}
