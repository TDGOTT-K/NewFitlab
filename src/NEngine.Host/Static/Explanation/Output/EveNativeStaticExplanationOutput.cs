using System.Globalization;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Dogma;

namespace NEngine.Host.Static.Output;

/// <summary>Cold projection of already obtained initial computation and ordered reads.</summary>
public static class EveNativeStaticExplanationOutput
{
    public static byte[] Serialize(EveNativeStaticExplanationResult result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("format", "native-static-explanation-output-v1");
            writer.WritePropertyName("result");
            writer.WriteRawValue(EveNativeStaticOutput.Serialize(new(result.InstanceAdmission,
                result.GraphAdmission, result.Explanation?.Evaluation, result.Application,
                result.QualificationPlanning, result.Qualification, result.ChargeValidation)));
            writer.WritePropertyName("explanation");
            WriteExplanation(writer, result.Explanation);
            writer.WriteEndObject();
        }
        return stream.ToArray();
    }

    internal static void WriteExplanation(Utf8JsonWriter writer, EveNativeQueryExplanation? explanation)
    {
        if (explanation is null) { writer.WriteNullValue(); return; }
        writer.WriteStartObject();
        writer.WriteStartArray("events");
        foreach (var action in explanation.Events) Event(writer, action);
        writer.WriteEndArray();
        writer.WriteStartArray("slots");
        foreach (var slot in explanation.Slots) Slot(writer, slot);
        writer.WriteEndArray();
        writer.WriteStartArray("reads");
        foreach (var read in explanation.Reads)
            JsonSerializer.Serialize(writer, new
            {
                requestIndex = read.RequestIndex, rootOrdinal = read.RootOrdinal, slot = read.Slot,
                key = Key(read.Key), resultRequestIndex = read.Result.RequestIndex
            });
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Event(Utf8JsonWriter writer, EveNativeExplanationEvent action)
    {
        var value = action.ReplayEvent;
        writer.WriteStartObject();
        Field(writer, "kind", value.Kind.ToString());
        Field(writer, "slot", value.Slot);
        Field(writer, "modifierId", value.ModifierId);
        Field(writer, "operation", value.Operation?.ToString());
        Field(writer, "sourceKind", value.SourceKind?.ToString());
        Field(writer, "relatedSlot", value.RelatedSlot);
        Field(writer, "nodeIndex", value.NodeIndex);
        Field(writer, "formulaOperation", value.FormulaOperation?.ToString());
        Field(writer, "group", value.Group);
        Field(writer, "rank", value.Rank);
        Number(writer, "input", value.Input);
        Number(writer, "operand", value.Operand);
        Number(writer, "factor", value.Factor);
        Number(writer, "penalty", value.Penalty);
        Number(writer, "result", value.Result);
        Field(writer, "fault", value.Fault.ToString());
        Field(writer, "key", Key(action.Key));
        Field(writer, "relatedKey", action.RelatedKey is { } key ? Key(key) : null);
        Field(writer, "modifier", Modifier(action.Modifier));
        writer.WriteEndObject();
    }

    private static void Slot(Utf8JsonWriter writer, EveNativeExplanationSlot slot)
    {
        writer.WriteStartObject();
        Field(writer, "slot", slot.ReplaySlot.Slot);
        Number(writer, "value", slot.ReplaySlot.Value);
        Field(writer, "fault", slot.ReplaySlot.Fault.ToString());
        Field(writer, "key", Key(slot.Key));
        Field(writer, "itemId", slot.Item.Id);
        Field(writer, "definition", Definition(slot.Definition));
        Field(writer, "unit", slot.Unit is { } unit ? new { record = Record(unit.Record), name = unit.Name } : null);
        Field(writer, "explicitValue", slot.ExplicitValue is { } value ? new
        { value = value.Value, valueBits = Bits(value.Value), origin = value.Origin, source = Record(value.Source) }
            : null);
        Field(writer, "origin", slot.Origin);
        Field(writer, "baseSource", Record(slot.BaseSource));
        writer.WriteEndObject();
    }

    private static void Number(Utf8JsonWriter writer, string name, double? value)
    {
        Field(writer, name, value is double number && double.IsFinite(number) ? value : null);
        Field(writer, name + "Bits", Bits(value));
        Field(writer, name + "Class", value is not double v ? null : double.IsFinite(v) ? "finite"
            : double.IsPositiveInfinity(v) ? "positiveInfinity" : double.IsNegativeInfinity(v) ? "negativeInfinity"
            : "nan");
    }

    private static void Field<T>(Utf8JsonWriter writer, string name, T value)
    { writer.WritePropertyName(name); JsonSerializer.Serialize(writer, value); }

    private static object Key(AttributeKey key) => new { itemId = key.Item, attributeId = key.Attribute };

    private static object? Modifier(EveNativeEdgeSource? source) => source is null ? null : new
    {
        selectionIndex = source.SelectionIndex,
        selection = new { sourceId = source.Selection.SourceId, effectId = source.Selection.EffectId },
        effectSource = Record(source.EffectSource),
        edge = new
        {
            id = source.Edge.Id, sourceId = source.Edge.SourceId, sourceAttribute = source.Edge.SourceAttribute,
            targetId = source.Edge.TargetId, targetAttribute = source.Edge.TargetAttribute,
            operation = source.Edge.Operation, penaltyEligible = source.Edge.PenaltyEligible,
            effectId = source.Edge.EffectId, penaltyGroup = source.Edge.PenaltyGroup, formula = source.Edge.Formula
        }
    };

    private static object Definition(EveAttributeMetadata definition) => new
    {
        record = Record(definition.Record), name = definition.Name, unitId = definition.UnitId,
        defaultValue = definition.DefaultValue, defaultValueBits = Bits(definition.DefaultValue),
        stackable = definition.Stackable, minAttributeId = definition.MinAttributeId,
        maxAttributeId = definition.MaxAttributeId
    };

    private static object? Record(EveStaticRecord? record) => record is null ? null : new
    {
        table = record.Table.ToString(), id = record.Id, status = record.Status.ToString(),
        sources = record.Sources.Select(s => new
        {
            file = new { path = s.File.Path, bytes = s.File.Bytes, sha256 = s.File.Sha256, gitBlob = s.File.GitBlob },
            line = s.Line
        })
    };

    private static string? Bits(double? value) => value is double number
        ? BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture) : null;
}
