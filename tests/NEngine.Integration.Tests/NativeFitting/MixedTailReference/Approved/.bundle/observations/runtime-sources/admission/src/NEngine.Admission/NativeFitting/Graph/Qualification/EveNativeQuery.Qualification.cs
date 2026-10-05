using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public sealed partial class AdmittedEveNativeQuery
{
    private readonly IReadOnlyList<int> qualificationSlots = Array.Empty<int>();
    private readonly EveNativeQualificationSource[] qualificationSources = [];
    private readonly EveNativeQualificationCapability? qualificationCapability;

    internal AdmittedEveNativeQuery(EveFitInstancePlan plan, IReadOnlyList<EveNativeEffectSelection> selections,
        IReadOnlyList<StaticAttributeQuery> queries, IReadOnlyList<EveDeclarativeEffectPlan> expansions,
        IReadOnlyList<EveDeclarativeSemanticBinding> bindings, EveNativeQueryPreparation[] preparations,
        CompiledAttributeGraph compiled, int[] rootIndices, int unsupported, string selectionSha256,
        AttributeGraph graph, List<EveNativeEdgeSource> edges, AdmittedEveNativeQualificationRootPlan? rootPlan,
        GraphSegmentedPrefixCompileResult prefix, EveNativeQualificationSource[] sources)
        : this(plan, selections, queries, expansions, bindings, preparations, compiled, rootIndices,
            unsupported, selectionSha256, graph, edges)
    {
        QualificationRootPlan = rootPlan; qualificationSlots = prefix.QualificationRootSlots;
        qualificationSources = sources;
        if (prefix.StoppedSegment == GraphRootSegment.Qualification)
            qualificationCapability = new(prefix.StoppedRootIndex, prefix.Error, prefix.Location);
    }

    public AdmittedEveNativeQualificationRootPlan? QualificationRootPlan { get; }
    public string? RootPlanSha256 => QualificationRootPlan?.RootPlanSha256;

    /// <summary>Create one initial state without consuming any qualification root.</summary>
    public EveNativeQualificationSession BeginQualifiedEvaluation() => conditional is null
        ? new(this, compiled!.CreateState(), null) : new(this, new EveNativeConditionalSession(this, false));

    /// <summary>Create one initial topology replay without consuming any qualification root.</summary>
    public EveNativeQualificationSession BeginQualifiedExplanation()
        => conditional is null ? new(this, null, AttributeEvaluationReplay.ReplayInitialEvaluation(compiled!.Program))
            : new(this, new EveNativeConditionalSession(this, true));

    internal IReadOnlyList<int> QualificationSlots => qualificationSlots;
    internal EveNativeQualificationCapability? QualificationCapability => qualificationCapability;
    internal EveNativeQualificationSource QualificationSource(int index) => qualificationSources[index];
    internal EveNativeQueryEvaluation EvaluateQualified(AttributeState state, bool release)
        => ReadInitialEvaluation(state.FaultOf, state.Get, release: release);
}
