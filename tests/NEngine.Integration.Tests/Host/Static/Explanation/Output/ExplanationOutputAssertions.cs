using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Dogma;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.Host.Static.Output;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Explanation.Output;

internal static class ExplanationOutputAssertions
{
    internal static byte[] Check(EveNativeStaticExplanationResult result)
    {
        var bytes = EveNativeStaticExplanationOutput.Serialize(result);
        using var document = JsonDocument.Parse(bytes);
        var json = document.RootElement;
        Shape(json, "format", "result", "explanation");
        Scalar(json.GetProperty("format"), "native-static-explanation-output-v1");
        // Only compose the T118 baseline with these exact original objects; never construct an explanation.
        var baseline = Assert.IsType<EveNativeStaticResult>(Activator.CreateInstance(typeof(EveNativeStaticResult),
            BindingFlags.Instance | BindingFlags.NonPublic, null,
            [result.InstanceAdmission, result.GraphAdmission, result.Explanation?.Evaluation],
            CultureInfo.InvariantCulture));
        Assert.Same(result.InstanceAdmission, baseline.InstanceAdmission);
        Assert.Same(result.GraphAdmission, baseline.GraphAdmission);
        Assert.Same(result.Explanation?.Evaluation, baseline.Evaluation);
        using var checkedBase = OutputAssertions.Check(baseline);
        Assert.Equal(EveNativeStaticOutput.Serialize(baseline), Encoding.UTF8.GetBytes(json.GetProperty("result")
            .GetRawText()));
        Optional(json.GetProperty("explanation"), result.Explanation, (j, e) =>
        {
            Shape(j, "events", "slots", "reads");
            List(j.GetProperty("events"), e.Events, Event);
            List(j.GetProperty("slots"), e.Slots, Slot);
            List(j.GetProperty("reads"), e.Reads, (rj, r) =>
            {
                Shape(rj, "requestIndex", "rootOrdinal", "slot", "key", "resultRequestIndex");
                Members(rj, r, "RequestIndex", "RootOrdinal", "Slot");
                Key(rj.GetProperty("key"), r.Key);
                Scalar(rj.GetProperty("resultRequestIndex"), r.Result.RequestIndex);
                Assert.Same(e.Evaluation.Results[r.RequestIndex], r.Result);
                Assert.Equal(r.RequestIndex, r.Result.RequestIndex);
                Assert.Equal(r.Key, r.Result.Query.Key);
                Assert.Equal(e.Slots[r.Slot].Key, r.Key);
            });
        });
        return bytes;
    }

    private static void Event(JsonElement json, EveNativeExplanationEvent action)
    {
        Shape(json, "kind", "slot", "modifierId", "operation", "sourceKind", "relatedSlot", "nodeIndex",
            "formulaOperation", "group", "rank", "input", "inputBits", "inputClass", "operand", "operandBits",
            "operandClass", "factor", "factorBits", "factorClass", "penalty", "penaltyBits", "penaltyClass",
            "result", "resultBits", "resultClass", "fault", "key", "relatedKey", "modifier");
        Members(json, action.ReplayEvent, "Kind", "Slot", "ModifierId", "Operation", "SourceKind", "RelatedSlot",
            "NodeIndex", "FormulaOperation", "Group", "Rank", "Fault");
        Triple(json, "input", action.ReplayEvent.Input); Triple(json, "operand", action.ReplayEvent.Operand);
        Triple(json, "factor", action.ReplayEvent.Factor); Triple(json, "penalty", action.ReplayEvent.Penalty);
        Triple(json, "result", action.ReplayEvent.Result);
        Key(json.GetProperty("key"), action.Key);
        if (action.RelatedKey is { } related) Key(json.GetProperty("relatedKey"), related);
        else Scalar(json.GetProperty("relatedKey"), null);
        Optional(json.GetProperty("modifier"), action.Modifier, (j, m) =>
        {
            Shape(j, "selectionIndex", "selection", "effectSource", "edge");
            Members(j, m, "SelectionIndex");
            Shape(j.GetProperty("selection"), "sourceId", "effectId");
            Members(j.GetProperty("selection"), m.Selection, "SourceId", "EffectId");
            Record(j.GetProperty("effectSource"), m.EffectSource);
            var edge = j.GetProperty("edge");
            Shape(edge, "id", "sourceId", "sourceAttribute", "targetId", "targetAttribute", "operation",
                "penaltyEligible", "effectId", "penaltyGroup", "formula");
            Members(edge, m.Edge, "Id", "SourceId", "SourceAttribute", "TargetId", "TargetAttribute", "Operation",
                "PenaltyEligible", "EffectId", "PenaltyGroup", "Formula");
            Assert.Null(m.Edge.Formula);
        });
    }

    private static void Slot(JsonElement json, EveNativeExplanationSlot slot)
    {
        Shape(json, "slot", "value", "valueBits", "valueClass", "fault", "key", "itemId", "definition", "unit",
            "explicitValue", "origin", "baseSource");
        Members(json, slot.ReplaySlot, "Slot", "Fault"); Triple(json, "value", slot.ReplaySlot.Value);
        Key(json.GetProperty("key"), slot.Key); Scalar(json.GetProperty("itemId"), slot.Item.Id);
        var definition = json.GetProperty("definition");
        Shape(definition, "record", "name", "unitId", "defaultValue", "defaultValueBits", "stackable",
            "minAttributeId", "maxAttributeId");
        Members(definition, slot.Definition, "Name", "UnitId", "Stackable", "MinAttributeId", "MaxAttributeId");
        Finite(definition, "defaultValue", slot.Definition.DefaultValue);
        Record(definition.GetProperty("record"), slot.Definition.Record);
        Optional(json.GetProperty("unit"), slot.Unit, (j, u) =>
        { Shape(j, "record", "name"); Members(j, u, "Name"); Record(j.GetProperty("record"), u.Record); });
        Optional(json.GetProperty("explicitValue"), slot.ExplicitValue, (j, v) =>
        {
            Shape(j, "value", "valueBits", "origin", "source");
            Finite(j, "value", v.Value); Members(j, v, "Origin"); Record(j.GetProperty("source"), v.Source);
        });
        Scalar(json.GetProperty("origin"), slot.Origin); Record(json.GetProperty("baseSource"), slot.BaseSource);
    }

    private static void Key(JsonElement json, AttributeKey key)
    {
        Shape(json, "itemId", "attributeId");
        Scalar(json.GetProperty("itemId"), key.Item); Scalar(json.GetProperty("attributeId"), key.Attribute);
    }

    private static void Record(JsonElement json, EveStaticRecord? record) => Optional(json, record, (j, r) =>
    {
        Shape(j, "table", "id", "status", "sources"); Members(j, r, "Table", "Id", "Status");
        List(j.GetProperty("sources"), r.Sources, (sj, s) =>
        {
            Shape(sj, "file", "line"); Members(sj, s, "Line");
            Shape(sj.GetProperty("file"), "path", "bytes", "sha256", "gitBlob");
            Members(sj.GetProperty("file"), s.File, "Path", "Bytes", "Sha256", "GitBlob");
        });
    });

    private static void Triple(JsonElement json, string name, double? value)
    {
        if (value is null)
        {
            Scalar(json.GetProperty(name), null); Scalar(json.GetProperty(name + "Bits"), null);
            Scalar(json.GetProperty(name + "Class"), null); return;
        }
        if (double.IsFinite(value.Value)) Finite(json, name, value);
        else { Scalar(json.GetProperty(name), null); Bits(json.GetProperty(name + "Bits"), value.Value); }
        var expected = double.IsNaN(value.Value) ? "nan" : value.Value == double.PositiveInfinity
            ? "positiveInfinity" : value.Value == double.NegativeInfinity ? "negativeInfinity" : "finite";
        Scalar(json.GetProperty(name + "Class"), expected);
    }

    private static void Finite(JsonElement json, string name, double? value)
    {
        if (value is null)
        { Scalar(json.GetProperty(name), null); Scalar(json.GetProperty(name + "Bits"), null); return; }
        Assert.Equal(JsonValueKind.Number, json.GetProperty(name).ValueKind);
        Assert.Equal(BitConverter.DoubleToInt64Bits(value.Value),
            BitConverter.DoubleToInt64Bits(json.GetProperty(name).GetDouble()));
        Bits(json.GetProperty(name + "Bits"), value.Value);
    }

    private static void Bits(JsonElement json, double value)
    {
        var text = Assert.IsType<string>(json.GetString());
        Assert.Equal(16, text.Length); Assert.Equal(text.ToLowerInvariant(), text);
        Assert.Equal(unchecked((ulong)BitConverter.DoubleToInt64Bits(value)),
            ulong.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    private static void Members(JsonElement json, object actual, params string[] names)
    {
        foreach (var name in names)
            Scalar(json.GetProperty(char.ToLowerInvariant(name[0]) + name[1..]),
                actual.GetType().GetProperty(name)!.GetValue(actual));
    }

    private static void Scalar(JsonElement json, object? value)
    {
        switch (value)
        {
            case null: Assert.Equal(JsonValueKind.Null, json.ValueKind); break;
            case string s: Assert.Equal(s, json.GetString()); break;
            case Enum e: Assert.Equal(e.ToString(), json.GetString()); break;
            case bool b: Assert.Equal(b, json.GetBoolean()); break;
            case int i:
                Assert.Equal(i, json.GetInt32());
                Assert.DoesNotContain(".", json.GetRawText(), StringComparison.Ordinal);
                break;
            default: throw new InvalidOperationException(value.GetType().Name);
        }
    }

    private static void Shape(JsonElement json, params string[] names)
        => Assert.Equal(names, json.EnumerateObject().Select(p => p.Name));

    private static void Optional<T>(JsonElement json, T? actual, Action<JsonElement, T> check) where T : class
    {
        if (actual is null) Scalar(json, null);
        else { Assert.Equal(JsonValueKind.Object, json.ValueKind); check(json, actual); }
    }

    private static void List<T>(JsonElement json, IEnumerable<T> actual, Action<JsonElement, T> check)
    {
        var elements = json.EnumerateArray().ToArray(); var values = actual.ToArray();
        Assert.Equal(values.Length, elements.Length);
        for (var i = 0; i < values.Length; i++) check(elements[i], values[i]);
    }
}
