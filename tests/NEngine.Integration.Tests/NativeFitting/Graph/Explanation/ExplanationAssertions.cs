using System.Collections;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Explanation;

internal static class ExplanationAssertions
{
    internal static EveNativeQueryExplanation Check(AdmittedEveNativeQuery query, DogmaGraph graph,
        IReadOnlyList<EveSemanticBinding> bindings)
    {
        NativeGraphOracle.Compare(query, graph, bindings);
        var explanation = query.ExplainInitialEvaluation();
        Assert.Same(query, explanation.Query);
        ServiceAssertions.Evaluation(query.Evaluate(), explanation.Evaluation);
        var slots = explanation.Slots.ToDictionary(s => s.ReplaySlot.Slot);
        Assert.Equal(Enumerable.Range(0, slots.Count), explanation.Slots.Select(s => s.ReplaySlot.Slot));
        Assert.Equal(slots.Count, explanation.Slots.Select(s => s.Key).Distinct().Count());
        foreach (var slot in explanation.Slots)
        {
            var item = query.InstancePlan.Instances.Single(i => i.Id == slot.Key.Item);
            var definition = query.InstancePlan.Definitions.Single(d => d.Record.Id == slot.Key.Attribute);
            Assert.Same(item, slot.Item); Assert.Same(definition, slot.Definition);
            Assert.Same(definition.UnitId is int unit
                ? query.InstancePlan.Data.Units.Single(u => u.Record.Id == unit) : null, slot.Unit);
            item.Attributes.TryGetValue(slot.Key.Attribute, out var value);
            Assert.Same(value, slot.ExplicitValue);
            Assert.Equal(value?.Origin ?? (definition.DefaultValue.HasValue ? "declared_dogma_default" : null),
                slot.Origin);
            Assert.Same(value?.Source ?? (definition.DefaultValue.HasValue ? definition.Record : null),
                slot.BaseSource);
            Assert.NotEmpty(slot.Definition.Record.Sources);
            if (slot.BaseSource is { } source) Assert.NotEmpty(source.Sources);
        }
        var edges = query.Expansions.SelectMany(e => e.Edges).ToDictionary(e => e.Id);
        var wrappers = new Dictionary<string, EveNativeEdgeSource>(StringComparer.Ordinal);
        foreach (var action in explanation.Events)
        {
            var raw = action.ReplayEvent;
            Assert.Equal(slots[raw.Slot].Key, action.Key);
            Assert.Equal(raw.RelatedSlot is int related ? slots[related].Key : (NEngine.Dogma.AttributeKey?)null,
                action.RelatedKey);
            if (raw.ModifierId is not { } id) { Assert.Null(action.Modifier); continue; }
            var source = Assert.IsType<EveNativeEdgeSource>(action.Modifier);
            Assert.Same(edges[id], source.Edge);
            Assert.Same(query.Selections[source.SelectionIndex], source.Selection);
            Assert.Same(query.Expansions[source.SelectionIndex].EffectSource, source.EffectSource);
            Assert.Equal(new NEngine.Dogma.AttributeKey(source.Edge.TargetId, source.Edge.TargetAttribute), action.Key);
            if (raw.RelatedSlot.HasValue)
                Assert.Equal(new NEngine.Dogma.AttributeKey(source.Edge.SourceId, source.Edge.SourceAttribute),
                    action.RelatedKey);
            Assert.Equal((ModifierOperation)source.Edge.Operation, raw.Operation);
            Assert.NotEmpty(source.EffectSource.Sources);
            if (wrappers.TryGetValue(id, out var original)) Assert.Same(original, source);
            else wrappers.Add(id, source);
            foreach (var result in explanation.Evaluation.Results)
                foreach (var direct in result.Modifiers.Where(e => e.Edge.Id == id)) Assert.Same(direct, source);
        }
        var reached = explanation.Evaluation.Results.Where(r => r.Status == StaticQueryStatus.Success
            || r.Fault != AttributeFault.None).ToArray();
        Assert.Equal(reached.Select(r => r.RequestIndex), explanation.Reads.Select(r => r.RequestIndex));
        for (var i = 0; i < explanation.Reads.Count; i++)
        {
            var read = explanation.Reads[i];
            Assert.Equal(i, read.RootOrdinal); Assert.Equal(read.Result.Query.Key, read.Key);
            Assert.Equal(slots[read.Slot].Key, read.Key); Assert.Same(reached[i], read.Result);
            Assert.Equal(read.Result.Fault, slots[read.Slot].ReplaySlot.Fault);
            StaticDataFixture.Bits(read.Result.Value, slots[read.Slot].ReplaySlot.Value);
        }
        FrozenSteps(explanation, graph);
        SharedReplay(explanation, graph);
        ReadOnly(explanation.Events); ReadOnly(explanation.Slots); ReadOnly(explanation.Reads);
        ServiceAssertions.Evaluation(explanation.Evaluation, query.Evaluate());
        return explanation;
    }

    private static void SharedReplay(EveNativeQueryExplanation explanation, DogmaGraph frozen)
    {
        var graph = new NEngine.Dogma.AttributeGraph(frozen.Definitions.Values.Select(d =>
            new NEngine.Dogma.AttributeDefinition(d.Id, d.DefaultValue, d.Stackable,
                d.MinAttributeId, d.MaxAttributeId)).ToArray(),
            frozen.Items.Select(i => new NEngine.Dogma.AttributeItem(i.Id,
                i.Attributes.ToDictionary(v => v.Key, v => v.Value.Value))).ToArray(),
            frozen.Modifiers.Select(m => new NEngine.Dogma.AttributeModifier(m.Id,
                new(m.SourceId, m.SourceAttribute), new(m.TargetId, m.TargetAttribute),
                (ModifierOperation)m.Operation, m.PenaltyEligible, m.PenaltyGroup)).ToArray());
        var evaluation = explanation.Evaluation;
        var roots = evaluation.Results.Where(r => (evaluation.UnsupportedQueryIndex < 0
            || r.RequestIndex < evaluation.UnsupportedQueryIndex)
            && r.Status is not (StaticQueryStatus.UnknownItem or StaticQueryStatus.UnknownAttribute
                or StaticQueryStatus.DefaultNotAllowed)
            && !(r.Status == StaticQueryStatus.MissingValue && r.Fault == AttributeFault.None))
            .Select(r => r.Query.Key).ToArray();
        var compiled = NEngine.Dogma.DogmaProgramCompiler.Compile(graph, roots);
        Assert.True(compiled.Compiled);
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(compiled.Value!.Program);
        Assert.Equal(replay.Slots, explanation.Slots.Select(s => s.ReplaySlot));
        Assert.Equal(replay.Events, explanation.Events.Select(e => e.ReplayEvent));
        foreach (var slot in explanation.Slots)
        {
            Assert.Equal(compiled.Value.Key(slot.ReplaySlot.Slot), slot.Key);
            StaticDataFixture.Bits(replay.Slots[slot.ReplaySlot.Slot].Value, slot.ReplaySlot.Value);
        }
        for (var i = 0; i < replay.Events.Count; i++)
        {
            var expected = replay.Events[i]; var actual = explanation.Events[i].ReplayEvent;
            StaticDataFixture.Bits(expected.Input, actual.Input);
            StaticDataFixture.Bits(expected.Operand, actual.Operand);
            StaticDataFixture.Bits(expected.Factor, actual.Factor);
            StaticDataFixture.Bits(expected.Penalty, actual.Penalty);
            StaticDataFixture.Bits(expected.Result, actual.Result);
        }
    }

    private static void FrozenSteps(EveNativeQueryExplanation explanation, DogmaGraph graph)
    {
        // Independent frozen evaluation in topology order also verifies precomputed, unread slots.
        var evaluator = new DogmaEvaluator(graph);
        foreach (var end in explanation.Events.Where(e => e.ReplayEvent.Kind == AttributeReplayKind.SlotEnd))
        {
            var slot = explanation.Slots[end.ReplayEvent.Slot];
            if (slot.ReplaySlot.Fault != AttributeFault.None) continue;
            var trace = evaluator.Evaluate(slot.Key.Item, slot.Key.Attribute);
            StaticDataFixture.Bits(trace.Value, slot.ReplaySlot.Value);
            Assert.Equal(trace.Origin, slot.Origin); Assert.Equal(trace.UnitId, slot.Definition.UnitId);
            Assert.Equal(trace.Name, slot.Definition.Name);
            var applies = explanation.Events.Where(e => e.Key == slot.Key
                && e.ReplayEvent.Kind == AttributeReplayKind.Apply).ToArray();
            var steps = trace.Steps.Where(s => s.Formula is null).ToArray();
            Assert.Equal(steps.Select(s => s.ModifierId).Order(StringComparer.Ordinal),
                applies.Select(e => e.ReplayEvent.ModifierId!).Order(StringComparer.Ordinal));
            foreach (var action in applies)
            {
                var raw = action.ReplayEvent;
                var step = Assert.Single(steps, s => s.ModifierId == raw.ModifierId);
                Assert.Equal(step.EffectId, action.Modifier!.Edge.EffectId);
                Assert.Equal(step.SourceId, action.Modifier.Edge.SourceId);
                Assert.Equal(step.Operation, (int)raw.Operation!.Value);
                StaticDataFixture.Bits(step.Before, raw.Input); StaticDataFixture.Bits(step.SourceValue, raw.Operand);
                StaticDataFixture.Bits(step.Penalty, raw.Penalty); StaticDataFixture.Bits(step.After, raw.Result);
            }
            foreach (var action in explanation.Events.Where(e => e.Key == slot.Key
                && e.ReplayEvent.Kind is AttributeReplayKind.LowerApply or AttributeReplayKind.UpperApply))
            {
                var operation = action.ReplayEvent.Kind == AttributeReplayKind.LowerApply ? "maximum" : "minimum";
                var step = Assert.Single(trace.Steps, s => s.ModifierId == "attribute-bound:"
                    + trace.Key + ":" + operation);
                StaticDataFixture.Bits(step.Before, action.ReplayEvent.Input);
                StaticDataFixture.Bits(step.After, action.ReplayEvent.Result);
                Assert.Null(action.Modifier); Assert.NotNull(action.RelatedKey);
            }
        }
    }

    internal static void ReadOnly<T>(IReadOnlyList<T> values)
    {
        Assert.False(values is T[]); Assert.False(values is List<T>);
        var list = Assert.IsAssignableFrom<IList>(values);
        Assert.True(list.IsReadOnly); Assert.Throws<NotSupportedException>(() => list.Clear());
    }
}
