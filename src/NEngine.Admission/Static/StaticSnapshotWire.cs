using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Dogma;
using NEngine.Dogma.Import;

namespace NEngine.Admission.Static;

internal sealed class StaticSnapshotDocument
{
    internal required string Version { get; init; }
    internal required StaticSnapshotSource Source { get; init; }
    internal required string FitHash { get; init; }
    internal required string GraphHash { get; init; }
    internal required string ComputedGraphHash { get; init; }
    internal required string BaseTracesHash { get; init; }
    internal required AttributeGraph Graph { get; init; }
    internal required StaticSnapshotMetadata Metadata { get; init; }
    internal required IReadOnlyDictionary<AttributeKey, IReadOnlyList<StaticModifierMetadata>> ModifiersByTarget
    {
        get;
        init;
    }
    internal required IReadOnlySet<string> BaselineKeys { get; init; }
}

internal static partial class StaticSnapshotWire
{
    private const string Version = "eve-fitting-graph-snapshot-v1";
    private static readonly HashSet<string> DoubleFields = new(StringComparer.Ordinal)
    {
        "value", "defaultValue", "constant",
    };

    internal static StaticSnapshotDocument Parse(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            MaxDepth = 64,
            AllowDuplicateProperties = false,
        });
        var root = document.RootElement;
        RequireObject(root, "snapshot");
        RejectUnknown(root, "version", "source", "fitHash", "graphHash", "baseTracesHash",
            "evaluationKeys", "graph");
        var version = RequiredString(root, "version");
        var source = ParseSource(RequiredProperty(root, "source"));
        var fitHash = RequiredHash(root, "fitHash");
        var graphHash = RequiredHash(root, "graphHash");
        var baseTracesHash = RequiredHash(root, "baseTracesHash");
        var evaluationKeys = ParseKeys(RequiredProperty(root, "evaluationKeys"));
        var graphElement = RequiredProperty(root, "graph");
        RequireObject(graphElement, "graph");
        var graphJson = graphElement.GetRawText();
        var graph = FrozenGraphAdapter.Read(graphJson);
        var parsed = ParseGraphMetadata(graphElement, evaluationKeys);
        var computedGraphHash = TypedGraphHash(graphElement);
        var metadata = new StaticSnapshotMetadata(version, source, fitHash, graphHash, baseTracesHash,
            HashUtf8(json), ReadOnly(evaluationKeys), parsed.Definitions, parsed.Items, parsed.Modifiers);
        return new StaticSnapshotDocument
        {
            Version = version,
            Source = source,
            FitHash = fitHash,
            GraphHash = graphHash,
            ComputedGraphHash = computedGraphHash,
            BaseTracesHash = baseTracesHash,
            Graph = graph,
            Metadata = metadata,
            ModifiersByTarget = parsed.ModifiersByTarget,
            BaselineKeys = new HashSet<string>(evaluationKeys, StringComparer.Ordinal),
        };
    }

    internal static string HashUtf8(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static StaticSnapshotSource ParseSource(JsonElement element)
    {
        RequireObject(element, "source");
        RejectUnknown(element, "buildNumber", "archiveSha256", "indexSha256", "ruleVersion");
        var archive = RequiredHash(element, "archiveSha256");
        var index = RequiredHash(element, "indexSha256");
        return new(RequiredInt32(element, "buildNumber"), archive, index,
            RequiredString(element, "ruleVersion"));
    }

    private static List<string> ParseKeys(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() is < 1 or > 100000)
            throw new JsonException("evaluationKeys must contain between 1 and 100000 keys.");
        var keys = new List<string>(element.GetArrayLength());
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in element.EnumerateArray())
        {
            var key = StringValue(entry, "evaluationKeys");
            ParseKey(key, "evaluationKeys");
            if (!seen.Add(key)) throw new JsonException("Duplicate evaluation key: " + key);
            keys.Add(key);
        }
        return keys;
    }

    private static ParsedGraph ParseGraphMetadata(JsonElement graph, IReadOnlyList<string> evaluationKeys)
    {
        RejectUnknown(graph, "definitions", "items", "modifiers");
        var definitions = ParseDefinitions(RequiredProperty(graph, "definitions"));
        var items = ParseItems(RequiredProperty(graph, "items"));
        var modifiers = ParseModifiers(RequiredProperty(graph, "modifiers"));
        foreach (var key in evaluationKeys)
        {
            var parsed = ParseKey(key, "evaluationKeys");
            if (!items.ContainsKey(parsed.Item) || !definitions.ContainsKey(parsed.Attribute))
                throw new JsonException("Evaluation key is not present in the graph: " + key);
        }
        var byTarget = new Dictionary<AttributeKey, IReadOnlyList<StaticModifierMetadata>>();
        foreach (var modifier in modifiers)
        {
            var target = new AttributeKey(modifier.TargetId, modifier.TargetAttributeId);
            if (!byTarget.TryGetValue(target, out var existing))
                byTarget.Add(target, Array.AsReadOnly(new[] { modifier }));
            else
            {
                var copy = new StaticModifierMetadata[existing.Count + 1];
                for (var i = 0; i < existing.Count; i++) copy[i] = existing[i];
                copy[^1] = modifier;
                byTarget[target] = Array.AsReadOnly(copy);
            }
        }
        return new(
            new ReadOnlyDictionary<int, StaticDefinitionMetadata>(definitions),
            new ReadOnlyDictionary<string, StaticItemMetadata>(items),
            ReadOnly(modifiers),
            new ReadOnlyDictionary<AttributeKey, IReadOnlyList<StaticModifierMetadata>>(byTarget));
    }

    private static Dictionary<int, StaticDefinitionMetadata> ParseDefinitions(JsonElement element)
    {
        RequireObject(element, "definitions");
        var result = new Dictionary<int, StaticDefinitionMetadata>();
        foreach (var property in element.EnumerateObject())
        {
            var id = CanonicalInteger(property.Name, "definitions");
            var value = property.Value;
            if (value.ValueKind == JsonValueKind.Null) throw new JsonException("Null definition.");
            RequireObject(value, "definition");
            RejectUnknown(value, "id", "name", "unitId", "defaultValue", "stackable",
                "minAttributeId", "maxAttributeId");
            var definitionId = RequiredInt32(value, "id");
            if (definitionId != id) throw new JsonException("Definition key does not match its id.");
            if (!result.TryAdd(id, new(
                    id,
                    NullableString(value, "name"),
                    NullableInt(value, "unitId"),
                    NullableDouble(value, "defaultValue"),
                    RequiredBoolean(value, "stackable"),
                    NullableInt(value, "minAttributeId"),
                    NullableInt(value, "maxAttributeId"))))
                throw new JsonException("Duplicate definition.");
        }
        return result;
    }

    private static Dictionary<string, StaticItemMetadata> ParseItems(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array) throw new JsonException("items must be an array.");
        var result = new Dictionary<string, StaticItemMetadata>(StringComparer.Ordinal);
        foreach (var item in element.EnumerateArray())
        {
            RequireObject(item, "item");
            RejectUnknown(item, "id", "typeId", "groupId", "categoryId", "ownerId", "shipId",
                "locationId", "otherId", "online", "overheated", "requiredSkills", "attributes");
            var id = RequiredString(item, "id");
            var skills = ParseIntMap(item, "requiredSkills");
            var attributes = ParseValues(item, "attributes");
            var metadata = new StaticItemMetadata(id, RequiredInt32(item, "typeId"),
                RequiredInt32(item, "groupId"), RequiredInt32(item, "categoryId"),
                RequiredString(item, "ownerId"), RequiredString(item, "shipId"),
                NullableString(item, "locationId"), NullableString(item, "otherId"),
                RequiredBoolean(item, "online"), RequiredBoolean(item, "overheated"),
                new ReadOnlyDictionary<int, int>(skills),
                new ReadOnlyDictionary<int, StaticValueMetadata>(attributes));
            if (!result.TryAdd(id, metadata)) throw new JsonException("Duplicate item: " + id);
        }
        return result;
    }

    private static Dictionary<int, int> ParseIntMap(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var element)) return new();
        RequireObject(element, name);
        var result = new Dictionary<int, int>();
        foreach (var property in element.EnumerateObject())
        {
            var key = CanonicalInteger(property.Name, name);
            if (!result.TryAdd(key, Int32Value(property.Value, name)))
                throw new JsonException("Duplicate key in " + name + ".");
        }
        return result;
    }

    private static Dictionary<int, StaticValueMetadata> ParseValues(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var element)) return new();
        RequireObject(element, name);
        var result = new Dictionary<int, StaticValueMetadata>();
        foreach (var property in element.EnumerateObject())
        {
            var key = CanonicalInteger(property.Name, name);
            RequireObject(property.Value, "attribute value");
            RejectUnknown(property.Value, "value", "origin");
            var value = new StaticValueMetadata(RequiredDouble(property.Value, "value"),
                NullableString(property.Value, "origin"));
            if (!result.TryAdd(key, value)) throw new JsonException("Duplicate key.");
        }
        return result;
    }

    private static List<StaticModifierMetadata> ParseModifiers(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array) throw new JsonException("modifiers must be an array.");
        var result = new List<StaticModifierMetadata>(element.GetArrayLength());
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var modifier in element.EnumerateArray())
        {
            RequireObject(modifier, "modifier");
            RejectUnknown(modifier, "id", "sourceId", "sourceAttribute", "targetId", "targetAttribute",
                "operation", "penaltyEligible", "effectId", "penaltyGroup", "formula");
            var id = RequiredString(modifier, "id");
            if (!ids.Add(id)) throw new JsonException("Duplicate modifier: " + id);
            var formula = modifier.TryGetProperty("formula", out var formulaElement)
                && formulaElement.ValueKind != JsonValueKind.Null
                ? ParseFormula(formulaElement, 0)
                : null;
            result.Add(new(id, RequiredString(modifier, "sourceId"),
                RequiredInt32(modifier, "sourceAttribute"), RequiredString(modifier, "targetId"),
                RequiredInt32(modifier, "targetAttribute"), RequiredInt32(modifier, "operation"),
                RequiredBoolean(modifier, "penaltyEligible"), RequiredInt32(modifier, "effectId"),
                NullableString(modifier, "penaltyGroup") ?? "default", formula));
        }
        return result;
    }

    private static StaticFormulaMetadata ParseFormula(JsonElement element, int depth)
    {
        if (depth > 64) throw new JsonException("Formula depth exceeds document limit.");
        RequireObject(element, "formula");
        RejectUnknown(element, "operation", "constant", "itemId", "attributeId", "requirePositive", "arguments");
        var arguments = new List<StaticFormulaMetadata>();
        if (element.TryGetProperty("arguments", out var rawArguments))
        {
            if (rawArguments.ValueKind != JsonValueKind.Array)
                throw new JsonException("Formula arguments must be an array.");
            foreach (var argument in rawArguments.EnumerateArray())
            {
                if (argument.ValueKind == JsonValueKind.Null) throw new JsonException("Null formula argument.");
                arguments.Add(ParseFormula(argument, depth + 1));
            }
        }
        var itemId = NullableString(element, "itemId");
        var attributeId = NullableInt(element, "attributeId");
        if ((itemId is null) != (attributeId is null)) throw new JsonException("Formula reference is incomplete.");
        return new(RequiredString(element, "operation"), NullableDouble(element, "constant"), itemId,
            attributeId, element.TryGetProperty("requirePositive", out var positive)
                ? BooleanValue(positive, "requirePositive") : false,
            ReadOnly(arguments));
    }

    private static int CanonicalInteger(string text, string location)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            || value.ToString(CultureInfo.InvariantCulture) != text)
            throw new JsonException("Noncanonical integer key in " + location + ".");
        return value;
    }

    private static AttributeKey ParseKey(string text, string location)
    {
        var slash = text.LastIndexOf('/');
        if (slash <= 0 || slash == text.Length - 1
            || !int.TryParse(text[(slash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || id <= 0)
            throw new JsonException("Invalid key in " + location + ".");
        return new(text[..slash], id);
    }

    private static void WriteCanonical(
        Utf8JsonWriter writer,
        JsonElement element,
        string? propertyName = null)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(property.Name);
                WriteCanonical(writer, property.Value, property.Name);
            }
            writer.WriteEndObject();
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in element.EnumerateArray()) WriteCanonical(writer, item, propertyName);
            writer.WriteEndArray();
        }
        else if (element.ValueKind == JsonValueKind.Number && DoubleFields.Contains(propertyName ?? ""))
        {
            if (!element.TryGetDouble(out var number) || !double.IsFinite(number))
                throw new JsonException("Non-finite graph number.");
            writer.WriteNumberValue(number);
        }
        else element.WriteTo(writer);
    }

    private static void RequireObject(JsonElement element, string location)
    {
        if (element.ValueKind != JsonValueKind.Object) throw new JsonException(location + " must be an object.");
    }

    private static void RejectUnknown(JsonElement element, params string[] allowed)
    {
        var names = new HashSet<string>(allowed, StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
            if (!names.Contains(property.Name)) throw new JsonException("Unknown field: " + property.Name);
    }

    private static IReadOnlyList<T> ReadOnly<T>(IEnumerable<T> values) =>
        new ReadOnlyCollection<T>(values.ToArray());

    private sealed record ParsedGraph(
        IReadOnlyDictionary<int, StaticDefinitionMetadata> Definitions,
        IReadOnlyDictionary<string, StaticItemMetadata> Items,
        IReadOnlyList<StaticModifierMetadata> Modifiers,
        IReadOnlyDictionary<AttributeKey, IReadOnlyList<StaticModifierMetadata>> ModifiersByTarget);
}
