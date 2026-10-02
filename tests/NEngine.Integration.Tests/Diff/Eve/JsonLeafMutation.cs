using System.Globalization;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.Boundary;
using Xunit;

namespace NEngine.Integration.Tests.Diff.Eve;

internal static class JsonLeafMutation
{
    internal static string Change(string text, NestedMutation mutation)
    {
        var original = JsonNode.Parse(text)!;
        var changed = original.DeepClone();
        var (parent, key) = Parent(changed, mutation.LeafPath);
        var before = Child(parent, key)!;
        Assert.IsAssignableFrom<JsonValue>(before);
        JsonNode after = mutation.Encoding switch
        {
            "DoubleBits" => JsonValue.Create(ChangedBits(before.GetValue<string>()))!,
            "Int64" => JsonValue.Create(before.GetValue<long>() ^ 1)!,
            _ => throw new InvalidDataException("Unknown nested mutation encoding.")
        };
        Replace(parent, key, after);
        Assert.False(JsonNode.DeepEquals(original, changed));
        var result = changed.ToJsonString(BoundaryExactJson.Options);
        Assert.NotEqual(text, result);
        Assert.True(JsonNode.DeepEquals(changed, JsonNode.Parse(result)));
        // Restoring just the leaf proves this mutation changed no other JSON value.
        Replace(parent, key, before);
        Assert.True(JsonNode.DeepEquals(original, changed));
        return result;
    }

    internal static string Omit(string text, NestedMutation mutation)
    {
        var original = JsonNode.Parse(text)!;
        var changed = original.DeepClone();
        var (parent, key) = Parent(changed, mutation.LeafPath);
        var fields = Assert.IsType<JsonObject>(parent);
        var before = fields[key];
        Assert.NotNull(before);
        Assert.True(fields.Remove(key));
        Assert.False(JsonNode.DeepEquals(original, changed));
        var result = changed.ToJsonString(BoundaryExactJson.Options);
        Assert.True(JsonNode.DeepEquals(changed, JsonNode.Parse(result)));
        fields[key] = before;
        Assert.True(JsonNode.DeepEquals(original, changed));
        return result;
    }

    private static string ChangedBits(string text)
    {
        Assert.Matches("^0x[0-9A-F]{16}$", text);
        var bits = ulong.Parse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return "0x" + (bits ^ 1).ToString("X16", CultureInfo.InvariantCulture);
    }

    private static (JsonNode Parent, string Key) Parent(JsonNode root, string[] path)
    {
        Assert.NotEmpty(path);
        var current = root;
        foreach (var part in path[..^1]) current = Child(current, part)!;
        Assert.NotNull(current);
        return (current, path[^1]);
    }

    private static JsonNode? Child(JsonNode node, string key) => node is JsonArray array
        ? array[int.Parse(key, CultureInfo.InvariantCulture)] : node[key];
    private static void Replace(JsonNode node, string key, JsonNode value)
    {
        if (node is JsonArray array) array[int.Parse(key, CultureInfo.InvariantCulture)] = value;
        else node[key] = value;
    }
}
