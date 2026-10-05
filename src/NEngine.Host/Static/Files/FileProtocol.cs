using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static.Files;

internal sealed record FileQueries(IReadOnlyList<EveNativeEffectSelection> Selections,
    IReadOnlyList<StaticAttributeQuery> Queries);

internal static class FileProtocol
{
    internal static EveStaticDataBinding Binding(byte[] bytes, string path)
    {
        using var doc = Parse(bytes, path);
        var root = doc.RootElement;
        Object(root, path, "$", "format", "sourceCommit", "buildNumber", "officialArchiveSha256", "manifestSha256");
        return new(Text(root, "format", path, "$"), Text(root, "sourceCommit", path, "$"),
            Integer(root, "buildNumber", path, "$"), Text(root, "officialArchiveSha256", path, "$"),
            Text(root, "manifestSha256", path, "$"));
    }

    internal static IReadOnlyList<string> Paths(byte[] bytes, string path)
    {
        using var doc = Parse(bytes, path);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw FileErrors.Schema(path, "$", "Expected manifest object.");
        var array = Array(root, "files", path, "$");
        var paths = new List<string>();
        foreach (var entry in array.EnumerateArray())
        {
            var field = "$.files[" + paths.Count + "]";
            if (entry.ValueKind != JsonValueKind.Object)
                throw FileErrors.Schema(path, field, "Expected file object.");
            paths.Add(Text(entry, "path", path, field));
        }
        return paths;
    }

    internal static FileQueries Queries(byte[] bytes, string path)
    {
        using var doc = Parse(bytes, path);
        var root = doc.RootElement;
        Object(root, path, "$", "selections", "queries");
        var selections = new List<EveNativeEffectSelection>();
        foreach (var selection in Array(root, "selections", path, "$").EnumerateArray())
        {
            var field = "$.selections[" + selections.Count + "]";
            Object(selection, path, field, "sourceId", "effectId");
            selections.Add(new(Text(selection, "sourceId", path, field),
                Integer(selection, "effectId", path, field)));
        }
        return new(selections, QueryArray(root, path));
    }

    internal static FileQueries OrdinaryQueries(byte[] bytes, string path)
    {
        using var doc = Parse(bytes, path);
        Object(doc.RootElement, path, "$", "queries");
        return new([], QueryArray(doc.RootElement, path));
    }

    private static IReadOnlyList<StaticAttributeQuery> QueryArray(JsonElement root, string path)
    {
        var queries = new List<StaticAttributeQuery>();
        foreach (var query in Array(root, "queries", path, "$").EnumerateArray())
        {
            var field = "$.queries[" + queries.Count + "]";
            Object(query, path, field, "itemId", "attributeId", "allowDeclaredDefault");
            var allow = Required(query, "allowDeclaredDefault", path, field);
            if (allow.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw FileErrors.Schema(path, field + ".allowDeclaredDefault", "Expected bool.");
            queries.Add(new(Text(query, "itemId", path, field), Integer(query, "attributeId", path, field),
                allow.GetBoolean()));
        }
        return queries;
    }

    private static JsonDocument Parse(byte[] bytes, string path)
    {
        try { return JsonDocument.Parse(bytes); }
        catch (JsonException ex)
        {
            throw new FileInputException(FileErrors.Create(2, "Protocol", "Json", path, ex.LineNumber,
                ex.BytePositionInLine, ex.Path, detail: ex.Message));
        }
    }

    private static void Object(JsonElement value, string path, string field, params string[] names)
    {
        if (value.ValueKind != JsonValueKind.Object) throw FileErrors.Schema(path, field, "Expected object.");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
        {
            var location = field + "." + property.Name;
            if (!seen.Add(property.Name))
                throw FileErrors.Schema(path, location, "Duplicate field.", "DuplicateField");
            if (!names.Contains(property.Name, StringComparer.Ordinal))
                throw FileErrors.Schema(path, location, "Unknown field.");
        }
        foreach (var name in names) Required(value, name, path, field);
    }

    private static JsonElement Required(JsonElement value, string name, string path, string field)
        => value.TryGetProperty(name, out var member) ? member
            : throw FileErrors.Schema(path, field + "." + name, "Missing required field.");

    private static string Text(JsonElement value, string name, string path, string field)
    {
        var member = Required(value, name, path, field);
        if (member.ValueKind != JsonValueKind.String)
            throw FileErrors.Schema(path, field + "." + name, "Expected string.");
        return member.GetString()!;
    }

    private static int Integer(JsonElement value, string name, string path, string field)
    {
        var member = Required(value, name, path, field);
        if (member.ValueKind != JsonValueKind.Number || !member.TryGetInt32(out var number))
            throw FileErrors.Schema(path, field + "." + name, "Expected Int32.");
        return number;
    }

    private static JsonElement Array(JsonElement value, string name, string path, string field)
    {
        var member = Required(value, name, path, field);
        if (member.ValueKind != JsonValueKind.Array)
            throw FileErrors.Schema(path, field + "." + name, "Expected array.");
        return member;
    }
}
