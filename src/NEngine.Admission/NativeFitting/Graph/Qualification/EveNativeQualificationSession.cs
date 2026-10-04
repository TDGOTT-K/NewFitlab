using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public enum EveNativeQualificationStatus { Reading, Completed, Faulted, Unsupported, BlockedByConsumer }
public sealed record EveNativeQualificationCapability(int ReadIndex, GraphError Error, string Location);

/// <summary>A root attempt. Unsupported has no slot/value/fault and is not an actual read.</summary>
public sealed record EveNativeQualificationRead(int ReadIndex, AttributeKey Key, int? Slot,
    EveNativeQualificationStatus Status, double? Value, AttributeFault Fault, string Location,
    EveNativeQualificationSource Source)
{
    public long? ValueBits => Value is double value ? BitConverter.DoubleToInt64Bits(value) : null;
}

public sealed class EveNativeQualificationHistory
{
    internal EveNativeQualificationHistory(EveNativeQualificationStatus status,
        IReadOnlyList<EveNativeQualificationRead> reads, EveNativeQualificationCapability? capability)
    { Status = status; Reads = reads; Capability = capability; }
    public EveNativeQualificationStatus Status { get; }
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
    public EveNativeQualificationCapability? Capability { get; }
}

/// <summary>Ordered consumption of one state or replay. Reading completion is not business approval.</summary>
public sealed class EveNativeQualificationSession
{
    private readonly AdmittedEveNativeQuery query;
    private readonly AttributeState? state;
    private readonly AttributeEvaluationReplay? replay;
    private readonly List<EveNativeQualificationRead> reads = [];
    private bool? decision;
    private EveNativeQueryEvaluation? evaluation;
    private EveNativeQueryExplanation? explanation;

    internal EveNativeQualificationSession(AdmittedEveNativeQuery query, AttributeState? state,
        AttributeEvaluationReplay? replay)
    {
        this.query = query; this.state = state; this.replay = replay;
        Reads = reads.AsReadOnly();
        Status = RootCount == 0 ? EveNativeQualificationStatus.Completed : EveNativeQualificationStatus.Reading;
    }

    internal AdmittedEveNativeQuery Query => query;
    private int RootCount => query.QualificationRootPlan?.Roots.Count ?? 0;
    public IReadOnlyList<EveNativeQualificationRead> Reads { get; }
    public EveNativeQualificationStatus Status { get; private set; }
    public EveNativeQualificationCapability? Capability => query.QualificationCapability;
    public bool IsCompleted => decision.HasValue;
    public bool HasNextQualificationRoot => !IsCompleted && Status == EveNativeQualificationStatus.Reading;

    public EveNativeQualificationRead ReadNextQualificationRoot()
    {
        if (!HasNextQualificationRoot) throw new InvalidOperationException("No further qualification root reads.");
        var index = reads.Count;
        var key = query.QualificationRootPlan!.Roots[index].Key;
        if (index == query.QualificationSlots.Count)
        {
            Status = EveNativeQualificationStatus.Unsupported;
            return new(index, key, null, Status, null, AttributeFault.None, Capability!.Location,
                query.QualificationSource(index));
        }
        var slot = query.QualificationSlots[index];
        var fault = state is not null ? state.FaultOf(slot) : replay!.Slots[slot].Fault;
        var value = fault != AttributeFault.None ? (double?)null
            : state is not null ? state.Get(slot) : replay!.Slots[slot].Value;
        var status = fault == AttributeFault.None
            ? EveNativeQualificationStatus.Completed : EveNativeQualificationStatus.Faulted;
        var read = new EveNativeQualificationRead(index, key, slot, status, value, fault,
            $"qualificationRoots[{index}]", query.QualificationSource(index));
        reads.Add(read);
        if (fault != AttributeFault.None) Status = EveNativeQualificationStatus.Faulted;
        else if (reads.Count == RootCount) Status = EveNativeQualificationStatus.Completed;
        return read;
    }

    public EveNativeQueryEvaluation CompleteUserEvaluation(bool releaseUserReads)
    {
        if (state is null) throw new InvalidOperationException("This is an explanation session.");
        if (Close(releaseUserReads))
            evaluation = query.EvaluateQualified(state, CanRelease(releaseUserReads)) with
            { Qualification = History() };
        return evaluation!;
    }

    public EveNativeQueryExplanation CompleteUserExplanation(bool releaseUserReads)
    {
        if (replay is null) throw new InvalidOperationException("This is an evaluation session.");
        if (Close(releaseUserReads))
        {
            var result = query.ExplainQualified(replay, CanRelease(releaseUserReads));
            explanation = new(query, result.Evaluation with { Qualification = History() },
                result.Events, result.Slots, result.Reads);
        }
        return explanation!;
    }

    private bool CanRelease(bool release) => release && Status == EveNativeQualificationStatus.Completed;
    private EveNativeQualificationHistory? History() => query.QualificationRootPlan is null ? null
        : new(Status, Reads, Capability);

    private bool Close(bool release)
    {
        if (decision.HasValue)
        {
            if (decision.Value != release) throw new InvalidOperationException("Completion decision already fixed.");
            return false;
        }
        decision = release;
        if (Status == EveNativeQualificationStatus.Reading
            || (!release && Status == EveNativeQualificationStatus.Completed))
            Status = EveNativeQualificationStatus.BlockedByConsumer;
        return true;
    }
}
