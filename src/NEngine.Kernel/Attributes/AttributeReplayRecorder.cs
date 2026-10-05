namespace NEngine.Kernel.Attributes;

internal sealed class AttributeReplayRecorder(AttributeProgram program)
{
    private readonly List<AttributeReplayEvent> events = [];
    private int slot;

    internal void Start(int target, double value, bool hasBase)
    {
        slot = target;
        Add(new(AttributeReplayKind.SlotStart, slot, Input: hasBase ? value : null));
    }

    internal void End(double value, AttributeFault fault)
        => Add(new(AttributeReplayKind.SlotEnd, slot,
            Result: fault == AttributeFault.None ? value : null, Fault: fault));

    internal void Add(AttributeReplayEvent item) => events.Add(item);

    internal void Source(int index, CompiledModifier modifier, double value, AttributeFault fault)
        => Add(new(AttributeReplayKind.Source, slot, program.ModifierIds[index], modifier.Operation,
            modifier.SourceKind, modifier.SourceKind == ModifierSourceKind.Slot ? modifier.Source : null,
            Result: fault == AttributeFault.None ? value : null, Fault: fault));

    internal void Formula(int modifier, int nodeIndex, FormulaNode node, double? left,
        double? right, double? result, AttributeFault fault)
        => Add(new(AttributeReplayKind.Formula, slot, program.ModifierIds[modifier],
            SourceKind: ModifierSourceKind.Formula, RelatedSlot: node.Op == FormulaOp.Slot ? node.Slot : null,
            NodeIndex: nodeIndex, FormulaOperation: node.Op, Input: left, Operand: right,
            Result: result, Fault: fault));

    internal void Modifier(AttributeReplayKind kind, long order, ModifierOperation operation,
        double? input = null, double? operand = null, double? factor = null, double? penalty = null,
        double? result = null, AttributeFault fault = AttributeFault.None, int? group = null, int? rank = null)
    {
        // Initial replay has only static modifiers: their order encodes the original ordinal id rank.
        var idRank = (int)((order >> 24) - 1) / 2;
        var index = program.SlotIdsSorted[slot][idRank];
        Add(new(kind, slot, program.ModifierIds[index], operation, Group: group, Rank: rank,
            Input: input, Operand: operand, Factor: factor, Penalty: penalty, Result: result, Fault: fault));
    }

    internal AttributeEvaluationReplay Finish(AttributeState state)
    {
        var slots = new AttributeReplaySlot[program.SlotCount];
        for (var i = 0; i < slots.Length; i++)
        {
            var fault = state.FaultOf(i);
            slots[i] = new(i, fault == AttributeFault.None ? state.Get(i) : null, fault);
        }
        return new(events.AsReadOnly(), Array.AsReadOnly(slots));
    }

    internal AttributeInitialTrace FinishInitialized(AttributeState state)
    {
        var slots = new AttributeReplaySlot[state.InitializedSlotCount];
        var count = 0;
        for (var i = 0; i < program.SlotCount; i++)
        {
            if (!state.IsInitialSlotInitialized(i)) continue;
            var fault = state.FaultOf(i);
            slots[count++] = new(i, fault == AttributeFault.None ? state.Get(i) : null, fault);
        }
        // This recorder remains live across roots; returned traces must not alias its growing event list.
        var recorded = new AttributeReplayEvent[events.Count];
        events.CopyTo(recorded);
        return new(Array.AsReadOnly(recorded), Array.AsReadOnly(slots));
    }
}
