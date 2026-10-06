using NEngine.Kernel.Attributes;
using NEngine.Dogma;

namespace NEngine.Admission.NativeFitting;

public sealed partial class AdmittedEveNativeQuery
{
    /// <summary>Drain raw qualification reads, then explain users; business consumers must use a session.</summary>
    public EveNativeQueryExplanation ExplainInitialEvaluation()
    {
        RejectConditionalDrain();
        var session = BeginQualifiedExplanation();
        while (session.HasNextQualificationRoot) session.ReadNextQualificationRoot();
        return session.CompleteUserExplanation(true);
    }

    internal EveNativeQueryExplanation ExplainQualified(AttributeEvaluationReplay replay, bool release)
    {
        var reads = new List<EveNativeExplanationRead>();
        var evaluation = ReadInitialEvaluation(slot => replay.Slots[slot].Fault,
            slot => replay.Slots[slot].Value!.Value,
            (index, root, slot, result) => reads.Add(new(index, root, slot, compiled!.Key(slot), result)), release);
        return ProjectExplanation(evaluation, replay.Events, replay.Slots, reads.AsReadOnly(), compiled!.Key);
    }

    internal EveNativeQueryExplanation ProjectExplanation(EveNativeQueryEvaluation evaluation,
        IReadOnlyList<AttributeReplayEvent> recordedEvents, IReadOnlyList<AttributeReplaySlot> recordedSlots,
        IReadOnlyList<EveNativeExplanationRead> reads, Func<int, AttributeKey> keyOf)
    {
        var items = InstancePlan.Instances.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var definitions = InstancePlan.Definitions.ToDictionary(definition => definition.Record.Id);
        var units = InstancePlan.Data.Units.ToDictionary(unit => unit.Record.Id);
        var slots = new List<EveNativeExplanationSlot>();
        foreach (var slot in recordedSlots)
        {
            var key = keyOf(slot.Slot);
            var item = items[key.Item];
            var definition = definitions[key.Attribute];
            item.Attributes.TryGetValue(key.Attribute, out var explicitValue);
            var origin = explicitValue?.Origin
                ?? (definition.DefaultValue.HasValue ? "declared_dogma_default" : null);
            var source = explicitValue?.Source ?? (definition.DefaultValue.HasValue ? definition.Record : null);
            var unit = definition.UnitId is int id ? units[id] : null;
            slots.Add(new(slot, key, item, definition, unit, explicitValue, origin, source));
        }
        var modifiers = edges.ToDictionary(edge => edge.Edge.Id, StringComparer.Ordinal);
        var events = new List<EveNativeExplanationEvent>();
        foreach (var action in recordedEvents)
            events.Add(new(action, keyOf(action.Slot),
                action.RelatedSlot is int related ? keyOf(related) : null,
                action.ModifierId is { } id ? modifiers[id] : null));
        return new(this, evaluation, events.AsReadOnly(), slots.AsReadOnly(), reads);
    }
}
