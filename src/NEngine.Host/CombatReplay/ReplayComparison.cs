using System.Text.Json;

namespace NEngine.Host.CombatReplay;

internal static class ReplayComparison
{
    internal static string? Difference(JsonElement expected, JsonElement actual, string path)
    {
        if (expected.ValueKind != actual.ValueKind) return path;
        if (expected.ValueKind == JsonValueKind.Object)
        {
            var keys = expected.EnumerateObject().Select(p => p.Name)
                .Concat(actual.EnumerateObject().Select(p => p.Name)).Distinct().Order(StringComparer.Ordinal);
            foreach (var key in keys)
            {
                var child = path + "." + key;
                if (!expected.TryGetProperty(key, out var left) || !actual.TryGetProperty(key, out var right))
                    return child;
                if (Difference(left, right, child) is { } difference) return difference;
            }
            return null;
        }
        if (expected.ValueKind == JsonValueKind.Array)
        {
            var common = Math.Min(expected.GetArrayLength(), actual.GetArrayLength());
            for (var i = 0; i < common; i++)
                if (Difference(expected[i], actual[i], path + "[" + i + "]") is { } difference) return difference;
            return expected.GetArrayLength() == actual.GetArrayLength() ? null : path + "[" + common + "]";
        }
        return ReplayJson.Bytes(expected).AsSpan().SequenceEqual(ReplayJson.Bytes(actual)) ? null : path;
    }

    internal static JsonElement Element<T>(T value)
    {
        using var document = JsonDocument.Parse(ReplayJson.Bytes(value));
        return document.RootElement.Clone();
    }
}
