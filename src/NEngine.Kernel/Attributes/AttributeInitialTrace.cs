namespace NEngine.Kernel.Attributes;

// Sparse, closed snapshot of actual initial computation; physical slot IDs are never renumbered.
internal sealed class AttributeInitialTrace
{
    internal AttributeInitialTrace(IReadOnlyList<AttributeReplayEvent> events,
        IReadOnlyList<AttributeReplaySlot> slots)
    { Events = events; Slots = slots; }

    internal IReadOnlyList<AttributeReplayEvent> Events { get; }
    internal IReadOnlyList<AttributeReplaySlot> Slots { get; }
}
