using NEngine.Admission.EveStaticData;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

/// <summary>Initial topology computation and actual ordered reads over the original admitted query.</summary>
public sealed class EveNativeQueryExplanation
{
    internal EveNativeQueryExplanation(AdmittedEveNativeQuery query, EveNativeQueryEvaluation evaluation,
        IReadOnlyList<EveNativeExplanationEvent> events, IReadOnlyList<EveNativeExplanationSlot> slots,
        IReadOnlyList<EveNativeExplanationRead> reads)
    { Query = query; Evaluation = evaluation; Events = events; Slots = slots; Reads = reads; }

    public AdmittedEveNativeQuery Query { get; }
    public EveNativeQueryEvaluation Evaluation { get; }
    public IReadOnlyList<EveNativeExplanationEvent> Events { get; }
    public IReadOnlyList<EveNativeExplanationSlot> Slots { get; }
    public IReadOnlyList<EveNativeExplanationRead> Reads { get; }
}

public sealed class EveNativeExplanationEvent
{
    internal EveNativeExplanationEvent(AttributeReplayEvent replayEvent, AttributeKey key,
        AttributeKey? relatedKey, EveNativeEdgeSource? modifier)
    { ReplayEvent = replayEvent; Key = key; RelatedKey = relatedKey; Modifier = modifier; }

    public AttributeReplayEvent ReplayEvent { get; }
    public AttributeKey Key { get; }
    public AttributeKey? RelatedKey { get; }
    public EveNativeEdgeSource? Modifier { get; }
}

public sealed class EveNativeExplanationSlot
{
    internal EveNativeExplanationSlot(AttributeReplaySlot replaySlot, AttributeKey key, EveFitInstance item,
        EveAttributeMetadata definition, EveUnitMetadata? unit, EveFitInstanceValue? explicitValue,
        string? origin, EveStaticRecord? baseSource)
    {
        ReplaySlot = replaySlot; Key = key; Item = item; Definition = definition; Unit = unit;
        ExplicitValue = explicitValue; Origin = origin; BaseSource = baseSource;
    }

    public AttributeReplaySlot ReplaySlot { get; }
    public AttributeKey Key { get; }
    public EveFitInstance Item { get; }
    public EveAttributeMetadata Definition { get; }
    public EveUnitMetadata? Unit { get; }
    public EveFitInstanceValue? ExplicitValue { get; }
    public string? Origin { get; }
    public EveStaticRecord? BaseSource { get; }
}

public sealed class EveNativeExplanationRead
{
    internal EveNativeExplanationRead(int requestIndex, int rootOrdinal, int slot, AttributeKey key,
        EveNativeQueryValue result)
    { RequestIndex = requestIndex; RootOrdinal = rootOrdinal; Slot = slot; Key = key; Result = result; }

    public int RequestIndex { get; }
    public int RootOrdinal { get; }
    public int Slot { get; }
    public AttributeKey Key { get; }
    public EveNativeQueryValue Result { get; }
}
