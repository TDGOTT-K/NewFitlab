using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static;

public sealed class EveNativeStaticExplanationResult
{
    internal EveNativeStaticExplanationResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryExplanation? explanation)
        : this(instanceAdmission, graphAdmission, explanation, null) { }

    internal EveNativeStaticExplanationResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryExplanation? explanation,
        EveOrdinaryEffectResult? application)
    {
        InstanceAdmission = instanceAdmission; GraphAdmission = graphAdmission; Explanation = explanation;
        Application = application;
    }

    public EveNativeStaticState State => !InstanceAdmission.Succeeded ? EveNativeStaticState.InstanceRejected
        : Application is { Succeeded: false } ? EveNativeStaticState.ApplicationRejected
        : GraphAdmission!.Succeeded ? EveNativeStaticState.Evaluated : EveNativeStaticState.GraphRejected;
    public EveFitInstanceResult InstanceAdmission { get; }
    public EveNativeGraphAdmissionResult? GraphAdmission { get; }
    public EveNativeQueryExplanation? Explanation { get; }
    public EveOrdinaryEffectResult? Application { get; }
}

public static class EveNativeStaticExplanation
{
    public static EveNativeStaticExplanationResult ExplainInitialEvaluation(EveNativeStaticService service,
        ReadOnlyMemory<byte> requestJson, IReadOnlyList<EveNativeEffectSelection> orderedSelections,
        IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var instances = EveFitInstanceAdmission.Compile(requestJson, service.Data);
        if (!instances.Succeeded) return new(instances, null, null);
        var graph = EveNativeGraphAdmission.Compile(instances.Plan!, service.Data, orderedSelections, orderedQueries);
        return new(instances, graph, graph.Query?.ExplainInitialEvaluation());
    }
}
