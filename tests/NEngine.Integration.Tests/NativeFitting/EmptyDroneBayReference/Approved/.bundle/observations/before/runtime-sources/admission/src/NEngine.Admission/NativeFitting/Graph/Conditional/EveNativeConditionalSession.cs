using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

// Owns one deferred initial state and two independent logical eligibility caches.
internal sealed class EveNativeConditionalSession
{
    private readonly AdmittedEveNativeQuery query;
    private readonly ConditionalRootCursor qualification;
    private readonly ConditionalRootCursor user;
    private readonly AttributeState state;
    private readonly AttributeReplayRecorder? recorder;
    private readonly int[] slots;
    private int ordinal;
    private int spanIndex;
    private EveNativeQualificationRead? pending;

    internal EveNativeConditionalSession(AdmittedEveNativeQuery query, bool explain)
    {
        this.query = query;
        Explain = explain;
        var descriptor = query.Conditional;
        qualification = descriptor.CreateQualificationCursor();
        user = descriptor.CreateUserCursor();
        recorder = explain ? new(descriptor.Program) : null;
        state = AttributeState.CreateDeferredInitial(descriptor.Program, recorder);
        slots = new int[descriptor.Program.SlotCount];
    }

    internal bool Explain { get; }
    internal bool HasNext => pending is null && ordinal < query.QualificationRootPlan!.Roots.Count;
    internal bool Finished => pending is null && ordinal == query.QualificationRootPlan!.Roots.Count;
    internal EveNativeQualificationCapability? Capability { get; private set; }

    internal EveNativeQualificationRead Read(int readIndex)
    {
        var root = query.QualificationRootPlan!.Roots[ordinal];
        var attempt = qualification.TryRoot(ordinal);
        if (!attempt.Succeeded)
        {
            Capability = new(readIndex, attempt.Error, attempt.Location) { PlanOrdinal = ordinal };
            return new(readIndex, root.Key, null, EveNativeQualificationStatus.Unsupported, null,
                AttributeFault.None, attempt.Location, query.QualificationSource(ordinal))
            { PlanOrdinal = ordinal };
        }
        Initialize(attempt.DependencyPostOrderSlots);
        var fault = state.FaultOf(attempt.RootSlot);
        var read = new EveNativeQualificationRead(readIndex, root.Key, attempt.RootSlot,
            fault == AttributeFault.None ? EveNativeQualificationStatus.Completed
                : EveNativeQualificationStatus.Faulted,
            fault == AttributeFault.None ? state.Get(attempt.RootSlot) : null, fault,
            $"qualificationRoots[{ordinal}]", query.QualificationSource(ordinal)) { PlanOrdinal = ordinal };
        var spans = query.QualificationRootPlan.ReloadSpans;
        if (fault == AttributeFault.None && spanIndex < spans.Count && spans[spanIndex].SelectorOrdinal == ordinal)
            pending = read;
        ordinal++;
        return read;
    }

    internal void Resolve(EveNativeQualificationRead selector)
    {
        if (pending is null || !ReferenceEquals(pending, selector))
            throw new InvalidOperationException("Only this session's pending selector read can resolve a reload span.");
        if (selector.Value != 1) ordinal += 3;
        pending = null;
        spanIndex++;
    }

    private void Initialize(IReadOnlyList<int> postorder)
    {
        for (var i = 0; i < postorder.Count; i++) slots[i] = postorder[i];
        state.InitializeInitialSlots(slots.AsSpan(0, postorder.Count));
    }

    internal EveNativeQueryEvaluation Evaluate(bool release, List<EveNativeExplanationRead> reads)
        => query.ReadConditionalUsers(state, user, Initialize, release, reads);

    internal EveNativeQueryExplanation Finish(EveNativeQueryEvaluation evaluation,
        IReadOnlyList<EveNativeExplanationRead> reads)
    {
        var trace = recorder!.FinishInitialized(state);
        return query.ProjectExplanation(evaluation, trace.Events, trace.Slots, reads, query.Conditional.Key);
    }
}
