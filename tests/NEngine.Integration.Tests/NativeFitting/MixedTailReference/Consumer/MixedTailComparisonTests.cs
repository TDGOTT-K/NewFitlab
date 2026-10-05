using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

public sealed class MixedTailComparisonTests
{
    [Theory]
    [InlineData("missing-field")]
    [InlineData("null")]
    [InlineData("binary64")]
    [InlineData("array-order")]
    [InlineData("source-order")]
    [InlineData("source-field")]
    [InlineData("raw-zero-sign")]
    [InlineData("object-key-order")]
    [InlineData("weapons-key-order")]
    public void FullComparisonRejectsFiniteCorruption(string mutation)
    {
        var expected = MixedTailBundle.Read("observations/cases/gun-missile/observed.json");
        var actual = expected.DeepClone().AsObject();
        var analysis = actual["Analysis"]!.AsObject();
        switch (mutation)
        {
            case "missing-field": Assert.True(analysis.Remove("Resources")); break;
            case "null": Assert.Null(actual["AnalyzeFailure"]); actual["AnalyzeFailure"] = new JsonObject(); break;
            case "binary64":
                var weapon = analysis["Weapons"]!.AsObject().First().Value!;
                var bits = ulong.Parse(weapon["CycleSeconds"]!.GetValue<string>(), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture);
                weapon["CycleSeconds"] = (bits ^ 1).ToString("x16", CultureInfo.InvariantCulture);
                break;
            case "array-order": Swap(actual["SelectedSourceInventory"]!.AsArray()); break;
            case "object-key-order":
                Reverse(analysis);
                RejectBytes(expected, actual, mutation);
                return;
            case "weapons-key-order":
                Reverse(analysis["Weapons"]!.AsObject());
                HullJson.Equal(expected, actual, "sorted-comparison-cannot-prove-weapons-order");
                Assert.ThrowsAny<XunitException>(() => MixedTailShape.WeaponOrder(actual,
                    new[] { "z.gun.20", "a.missile.3" }));
                RejectBytes(expected, actual, mutation);
                return;
            case "source-order":
                // Trace dependency Sources are strings; raw record Sources carry RawLine objects.
                var sources = Find(actual, "Sources", node => node is JsonArray a && a.Count >= 2)!.AsArray();
                Swap(sources); break;
            case "source-field":
                var source = Find(actual, "Sources", node => RecordSources(node, 1))!.AsArray()[0]!;
                source["RawLine"] = source["RawLine"]!.GetValue<string>() + " "; break;
            case "raw-zero-sign":
                var raw = Find(actual, "Raw", node => node is JsonObject o && o.Any(p => Zero(p.Value)))!.AsObject();
                var field = raw.First(p => Zero(p.Value)).Key;
                using (var doc = JsonDocument.Parse(raw[field]!.ToJsonString()))
                    raw[field] = JsonNode.Parse(BitConverter.DoubleToInt64Bits(doc.RootElement.GetDouble()) == 0
                        ? "-0" : "0");
                break;
        }
        Assert.ThrowsAny<XunitException>(() => HullJson.Equal(expected, actual, mutation));
        RejectBytes(expected, actual, mutation);
    }

    [Fact]
    public void FullComparisonRejectsChangedExceptionMessage()
    {
        var expected = MixedTailBundle.Read("observations/cases/first-reload-later-final/observed.json");
        var actual = expected.DeepClone();
        actual["CompileFailure"]!["Message"] = "module.launcher2/1795";
        Assert.ThrowsAny<XunitException>(() => HullJson.Equal(expected, actual, "exception/message"));
        RejectBytes(expected, actual, "exception/message");
    }

    [Fact]
    public void HistoricalRunCannotBindAnotherRuntimeOrCaptureInput()
    {
        var expected = MixedTailBundle.Read("manifest.json")["identity"]!;
        foreach (var group in new[] { "inputs", "runtime" })
        {
            var altered = expected.DeepClone();
            var entry = altered[group]!.AsArray()[0]!;
            var hash = entry["sha256"]!.GetValue<string>();
            entry["sha256"] = (hash[0] == '0' ? "1" : "0") + hash[1..];
            Assert.ThrowsAny<XunitException>(() => HullJson.Equal(expected, altered, "historical/" + group));
            RejectBytes(expected, altered, "historical/" + group);
        }
    }

    [Fact]
    public void HistoricalRuntimeActuallyRejectsAnotherDll()
    {
        var runtime = MixedTailBundle.Read("manifest.json")["identity"]!["runtime"]!.AsArray();
        var entry = Assert.Single(runtime, r => r!["slot"]!.GetValue<string>() == "capture.dll")!;
        var other = Assert.Single(runtime, r => r!["slot"]!.GetValue<string>() == "loaded-oracle.dll")!;
        var capture = Path.Combine(MixedTailBundle.DirectoryPath, "runtime", entry["path"]!.GetValue<string>());
        MixedTailBundle.RuntimeFile(capture, entry);
        var oracle = Path.Combine(MixedTailBundle.DirectoryPath, "runtime", other["path"]!.GetValue<string>());
        Assert.ThrowsAny<XunitException>(() => MixedTailBundle.RuntimeFile(oracle, entry));
    }

    [Theory]
    [InlineData("Line")]
    [InlineData("Field")]
    [InlineData("occurrence")]
    public void SourceControlComparisonRejectsChangedOccurrence(string mutation)
    {
        var expected = MixedTailBundle.Read("observations/cases/final56-select-raw2/control.json");
        var actual = expected.DeepClone();
        var changes = actual["Changes"]!.AsArray();
        var source = changes[0]!;
        switch (mutation)
        {
            case "Line": source["Line"] = source["Line"]!.GetValue<int>() + 1; break;
            case "Field": source["Field"] = "capacity"; break;
            case "occurrence": changes.Add(source.DeepClone()); break;
        }
        Assert.ThrowsAny<XunitException>(() => HullJson.Equal(expected, actual, "source-control/" + mutation));
        RejectBytes(expected, actual, mutation);
    }

    private static void RejectBytes(JsonNode expected, JsonNode actual, string mutation)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(expected, CalibrationCapture.Options);
        using var original = new MemoryStream(bytes);
        Assert.ThrowsAny<XunitException>(() => MixedTailFullJson.Equal(original, actual, mutation));
    }

    private static bool Zero(JsonNode? node)
    {
        if (node?.GetValueKind() != JsonValueKind.Number) return false;
        using var doc = JsonDocument.Parse(node.ToJsonString());
        return doc.RootElement.GetDouble() == 0;
    }

    private static bool RecordSources(JsonNode node, int minimum)
        => node is JsonArray array && array.Count >= minimum
            && array.All(item => item is JsonObject record && record["RawLine"] is not null);

    private static void Swap(JsonArray array)
    {
        Assert.True(array.Count >= 2);
        var first = array[0]!.DeepClone(); var second = array[1]!.DeepClone();
        Assert.False(JsonNode.DeepEquals(first, second));
        array[0] = second; array[1] = first;
    }

    private static void Reverse(JsonObject obj)
    {
        var fields = obj.Reverse().Select(p => (p.Key, Value: p.Value?.DeepClone())).ToArray();
        obj.Clear();
        foreach (var (key, value) in fields) obj.Add(key, value);
    }

    private static JsonNode? Find(JsonNode? node, string field, Func<JsonNode, bool> predicate)
    {
        if (node is JsonObject obj)
            foreach (var (key, value) in obj)
            {
                if (key == field && value is not null && predicate(value)) return value;
                var found = Find(value, field, predicate);
                if (found is not null) return found;
            }
        if (node is JsonArray array)
            foreach (var value in array)
            {
                var found = Find(value, field, predicate);
                if (found is not null) return found;
            }
        return null;
    }
}
