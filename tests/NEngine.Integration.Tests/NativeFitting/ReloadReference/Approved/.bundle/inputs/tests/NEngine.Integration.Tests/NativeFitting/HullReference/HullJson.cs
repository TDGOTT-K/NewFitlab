using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullReference;

internal static class HullJson
{
    // Full field sets, nulls, array order, raw numeric bits and encoded public double bits.
    internal static void Equal(JsonNode? expected, JsonNode? actual, string path)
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
        else if (expected is not null && actual is not null
            && expected.GetValueKind() == JsonValueKind.Number && actual.GetValueKind() == JsonValueKind.Number)
        {
            using var ed = JsonDocument.Parse(expected.ToJsonString());
            using var ad = JsonDocument.Parse(actual.ToJsonString());
            Assert.Equal(BitConverter.DoubleToInt64Bits(ed.RootElement.GetDouble()),
                BitConverter.DoubleToInt64Bits(ad.RootElement.GetDouble()));
        }
        else Assert.True(JsonNode.DeepEquals(expected, actual),
            path + ": expected " + expected?.ToJsonString() + "; actual " + actual?.ToJsonString());
    }
}
