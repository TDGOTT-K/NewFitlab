namespace NEngine.Kernel.Attributes;

public enum AttributeReplayKind : byte
{
    SlotStart, SlotEnd, Source, Formula, PenaltyFactor, Factor, Penalty, AssignmentCheck, Apply,
    LowerRead, UpperRead, LowerApply, UpperApply, BoundRangeCheck,
}

/// <summary>One actual initial evaluation action; absent operands were never obtained or used.</summary>
public readonly record struct AttributeReplayEvent(
    AttributeReplayKind Kind, int Slot, string? ModifierId = null, ModifierOperation? Operation = null,
    ModifierSourceKind? SourceKind = null, int? RelatedSlot = null, int? NodeIndex = null,
    FormulaOp? FormulaOperation = null, int? Group = null, int? Rank = null,
    double? Input = null, double? Operand = null, double? Factor = null, double? Penalty = null,
    double? Result = null, AttributeFault Fault = AttributeFault.None);

public readonly record struct AttributeReplaySlot(int Slot, double? Value, AttributeFault Fault);

/// <summary>Independent cold replay of initial topology, not recursive query or runtime history.</summary>
public sealed class AttributeEvaluationReplay
{
    internal AttributeEvaluationReplay(IReadOnlyList<AttributeReplayEvent> events,
        IReadOnlyList<AttributeReplaySlot> slots)
    { Events = events; Slots = slots; }

    public IReadOnlyList<AttributeReplayEvent> Events { get; }
    public IReadOnlyList<AttributeReplaySlot> Slots { get; }

    public static AttributeEvaluationReplay ReplayInitialEvaluation(AttributeProgram program)
        => AttributeState.ReplayInitial(program);
}
