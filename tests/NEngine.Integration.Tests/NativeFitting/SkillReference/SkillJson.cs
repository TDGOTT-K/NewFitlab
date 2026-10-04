using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.SkillReference;

internal static class SkillJson
{
    internal static JsonNode Read(string name) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(
        StaticDataFixture.Root, "tests/NEngine.Integration.Tests/NativeFitting/SkillReference", name)))!;

    // Complete field sets, all array positions, exact nulls and serialized IEEE64 strings.
    internal static void Equal(JsonNode? expected, JsonNode? actual, string path = "$")
    {
        if (expected is JsonObject e && actual is JsonObject a)
        {
            Assert.Equal(e.Select(p => p.Key).Order(StringComparer.Ordinal),
                a.Select(p => p.Key).Order(StringComparer.Ordinal));
            foreach (var pair in e) Equal(pair.Value, a[pair.Key], path + "/" + pair.Key);
        }
        else if (expected is JsonArray es && actual is JsonArray items)
        {
            Assert.Equal(es.Count, items.Count);
            for (var i = 0; i < es.Count; i++) Equal(es[i], items[i], path + "/" + i);
        }
        else Assert.True(JsonNode.DeepEquals(expected, actual),
            path + ": expected " + expected?.ToJsonString() + "; actual " + actual?.ToJsonString());
    }
}
