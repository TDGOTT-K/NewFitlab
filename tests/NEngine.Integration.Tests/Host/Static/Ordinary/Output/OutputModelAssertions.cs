using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

internal static class OutputModelAssertions
{
    internal static void Check(OutputRun run)
    {
        using var value = JsonDocument.Parse(EveOrdinaryStaticOutput.Serialize(run.Value));
        using var explanation = JsonDocument.Parse(EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation));
        Ordinary(value.RootElement, run.Value);
        Shape(explanation.RootElement, "format", "result", "explanation");
        Scalar(explanation.RootElement.GetProperty("format"), "native-ordinary-static-explanation-output-v1");
        var explainedValue = explanation.RootElement.GetProperty("result");
        // The test never reconstructs a domain object; it validates both real pipeline objects directly.
        Stages(explainedValue, run.Explanation.ChargeValidation, run.Explanation.Application,
            run.Explanation.QualificationPlanning, run.Explanation.Qualification,
            run.Explanation.Explanation?.Evaluation.Qualification);
        using var legacy = JsonDocument.Parse(EveNativeStaticExplanationOutput.Serialize(run.Explanation));
        Assert.Equal(legacy.RootElement.GetProperty("result").GetRawText(),
            explainedValue.GetProperty("result").GetRawText());
        Assert.Equal(legacy.RootElement.GetProperty("explanation").GetRawText(),
            explanation.RootElement.GetProperty("explanation").GetRawText());
        ExplanationBody(explanation.RootElement.GetProperty("explanation"), run.Explanation.Explanation);
        Assert.Equal(value.RootElement.GetRawText(), explainedValue.GetRawText());
    }

    private static void Ordinary(JsonElement json, EveNativeStaticResult result)
    {
        Assert.Equal(System.Text.Encoding.UTF8.GetString(EveNativeStaticOutput.Serialize(result)),
            json.GetProperty("result").GetRawText());
        Stages(json, result.ChargeValidation, result.Application, result.QualificationPlanning,
            result.Qualification, result.Evaluation?.Qualification);
    }

    private static void Stages(JsonElement json, EveOrdinaryChargeResult? charge, EveOrdinaryEffectResult? app,
        EveOrdinaryQualificationPlanningResult? planning, EveOrdinaryQualificationResult? qualification,
        EveNativeQualificationHistory? history)
    {
        Shape(json, "format", "result", "chargeValidation", "application", "qualificationPlanning", "qualification");
        Scalar(json.GetProperty("format"), "native-ordinary-static-output-v1");
        Check(json.GetProperty("chargeValidation"), charge, history);
        Check(json.GetProperty("application"), app, history);
        Check(json.GetProperty("qualificationPlanning"), planning, history);
        Check(json.GetProperty("qualification"), qualification, history);
    }

    internal static void Check(JsonElement json, object? actual, EveNativeQualificationHistory? history = null,
        string? reference = null)
    {
        if (actual is null) { Scalar(json, null); return; }
        if (reference == "id") { Scalar(json, Get(actual, "Id")); return; }
        if (reference == "json")
        {
            HullJson.Equal(System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(actual)),
                System.Text.Json.Nodes.JsonNode.Parse(json.GetRawText()), "original/formula");
            return;
        }
        switch (reference)
        {
            case "pairPlan":
                Fields(json, actual, OutputSchema.Pair
                    .Split(' ').Select(s => "Pair." + s).Concat(["RootOffset", "RootCount"]), history);
                return;
            case "flightRef": case "finalRef": Check(json, Get(actual, "Pair"), history, "pair"); return;
            case "tailRef": Check(json, Get(actual, "PairPlan.Pair"), history, "pair"); return;
            case "installation": Check(json, Get(actual, "Instances"), history); return;
            case "app": Fields(json, actual, ["inputSha256=Plan.InputSha256", "Succeeded"], history); return;
            case "chargePlan":
                Fields(json, actual, OutputSchema.Plan.Split(' ').Select(s => Camel(s) + "=Plan." + s)
                    .Append("Scope"), history); return;
            case "qualificationPlan":
                Fields(json, actual, new[] { "rootPlanSha256=RootPlan.RootPlanSha256" }.Concat(
                    OutputSchema.Plan.Split(' ').Select(s => Camel(s) + "=InstancePlan." + s)), history); return;
        }
        if (actual is IEnumerable sequence and not string)
        {
            var values = sequence.Cast<object?>().ToArray();
            Assert.Equal(values.Length, json.GetArrayLength());
            for (var i = 0; i < values.Length; i++)
            {
                if (values[i] is double number)
                { Shape(json[i], "value", "valueBits", "valueClass"); Number(json[i], "value", number); }
                else Check(json[i], values[i], history);
            }
        }
        else if (actual is string or Enum or bool or int) Scalar(json, actual);
        else Fields(json, actual, (reference == "pair" ? OutputSchema.Pair
            : actual is EveOrdinaryQualificationResult { Scope: (EveOrdinaryQualificationScope)6 }
                ? OutputSchema.Scope6Qualification : OutputSchema.For(actual.GetType().Name))
            .Split(' '), history);
    }

    private static void Fields(JsonElement json, object actual, IEnumerable<string> schema,
        EveNativeQualificationHistory? history, bool legacyNumbers = false)
    {
        var names = new List<string>();
        foreach (var entry in schema)
        {
            var parts = entry.Split('#'); var mapping = parts[0].Split('='); var path = mapping[^1];
            var name = mapping.Length == 2 ? mapping[0] : Camel(path.Split('.')[^1]);
            var value = path == "$history" ? history : Get(actual, path);
            var type = path == "$history" ? typeof(EveNativeQualificationHistory) : PropertyType(actual, path);
            names.Add(name);
            if (type == typeof(double) || type == typeof(double?))
            {
                names.Add(name + "Bits");
                if (!legacyNumbers) { names.Add(name + "Class"); Number(json, name, (double?)value); }
                else
                {
                    var number = (double?)value;
                    if (number.HasValue)
                    {
                        Assert.Equal(BitConverter.DoubleToInt64Bits(number.Value),
                            BitConverter.DoubleToInt64Bits(json.GetProperty(name).GetDouble()));
                        Scalar(json.GetProperty(name + "Bits"), BitConverter.DoubleToInt64Bits(number.Value)
                            .ToString("x16", CultureInfo.InvariantCulture));
                    }
                    else { Scalar(json.GetProperty(name), null); Scalar(json.GetProperty(name + "Bits"), null); }
                }
            }
            else Check(json.GetProperty(name), value, history, parts.Length == 2 ? parts[1] : null);
        }
        Assert.Equal(names, json.EnumerateObject().Select(p => p.Name));
    }

    private static void ExplanationBody(JsonElement json, EveNativeQueryExplanation? e)
    {
        if (e is null) { Scalar(json, null); return; }
        Shape(json, "events", "slots", "reads");
        Assert.Equal(e.Events.Count, json.GetProperty("events").GetArrayLength());
        for (var i = 0; i < e.Events.Count; i++)
        {
            var action = e.Events[i]; var row = json.GetProperty("events")[i];
            Fields(row, action, ("Kind Slot ModifierId Operation SourceKind RelatedSlot NodeIndex FormulaOperation "
                + "Group Rank Input Operand Factor Penalty Result Fault").Split(' ').Select(s =>
                    Camel(s) + "=ReplayEvent." + s).Concat(["Key", "RelatedKey", "Modifier"]), null);
        }
        Assert.Equal(e.Slots.Count, json.GetProperty("slots").GetArrayLength());
        for (var i = 0; i < e.Slots.Count; i++)
        {
            var slot = e.Slots[i]; var row = json.GetProperty("slots")[i];
            Shape(row, "slot", "value", "valueBits", "valueClass", "fault", "key", "itemId", "definition",
                "unit", "explicitValue", "origin", "baseSource");
            Scalar(row.GetProperty("slot"), slot.ReplaySlot.Slot); Number(row, "value", slot.ReplaySlot.Value);
            Scalar(row.GetProperty("fault"), slot.ReplaySlot.Fault); Check(row.GetProperty("key"), slot.Key);
            Scalar(row.GetProperty("itemId"), slot.Item.Id);
            Fields(row.GetProperty("definition"), slot.Definition,
                OutputSchema.For("EveAttributeMetadata").Split(' '), null, legacyNumbers: true);
            Check(row.GetProperty("unit"), slot.Unit);
            if (slot.ExplicitValue is { } v) Fields(row.GetProperty("explicitValue"), v,
                OutputSchema.For("EveFitInstanceValue").Split(' '), null, legacyNumbers: true);
            else Scalar(row.GetProperty("explicitValue"), null);
            Scalar(row.GetProperty("origin"), slot.Origin); Check(row.GetProperty("baseSource"), slot.BaseSource);
        }
        Assert.Equal(e.Reads.Count, json.GetProperty("reads").GetArrayLength());
        for (var i = 0; i < e.Reads.Count; i++)
        {
            var read = e.Reads[i]; var row = json.GetProperty("reads")[i];
            Fields(row, read, ["RequestIndex", "RootOrdinal", "Slot", "Key",
                "resultRequestIndex=Result.RequestIndex"], null);
            Assert.Same(e.Evaluation.Results[read.RequestIndex], read.Result);
            Assert.Equal(read.Key, e.Slots.Single(s => s.ReplaySlot.Slot == read.Slot).Key);
        }
    }

    private static object? Get(object actual, string path)
    {
        object? value = actual;
        foreach (var member in path.Split('.')) value = value!.GetType().GetProperty(member)!.GetValue(value);
        return value;
    }
    private static Type PropertyType(object actual, string path)
    {
        var type = actual.GetType();
        foreach (var member in path.Split('.')) type = type.GetProperty(member)!.PropertyType;
        return type;
    }
    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
    internal static void Number(JsonElement json, string name, double? expected)
    {
        var number = json.GetProperty(name); var bits = json.GetProperty(name + "Bits");
        var classification = json.GetProperty(name + "Class");
        if (expected is not double x)
        { Scalar(number, null); Scalar(bits, null); Scalar(classification, null); return; }
        if (double.IsFinite(x))
            Assert.Equal(BitConverter.DoubleToInt64Bits(x), BitConverter.DoubleToInt64Bits(number.GetDouble()));
        else Scalar(number, null);
        var text = bits.GetString()!; Assert.Equal(16, text.Length); Assert.Equal(text.ToLowerInvariant(), text);
        Assert.Equal(unchecked((ulong)BitConverter.DoubleToInt64Bits(x)),
            ulong.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        Scalar(classification, double.IsFinite(x) ? "finite" : double.IsPositiveInfinity(x) ? "positiveInfinity"
            : double.IsNegativeInfinity(x) ? "negativeInfinity" : "nan");
    }
    private static void Scalar(JsonElement json, object? value)
    {
        switch (value)
        {
            case null: Assert.Equal(JsonValueKind.Null, json.ValueKind); break;
            case string s: Assert.Equal(s, json.GetString()); break;
            case Enum e: Assert.Equal(e.ToString(), json.GetString()); break;
            case bool b: Assert.Equal(b, json.GetBoolean()); break;
            case int i: Assert.Equal(i, json.GetInt32()); break;
            default: throw new InvalidOperationException(value.GetType().FullName);
        }
    }
    private static void Shape(JsonElement json, params string[] names)
        => Assert.Equal(names, json.EnumerateObject().Select(p => p.Name));
}
