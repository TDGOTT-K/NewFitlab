using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static;

public sealed class EveNativeStaticExplanationResult
{
    internal EveNativeStaticExplanationResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryExplanation? explanation)
    { InstanceAdmission = instanceAdmission; GraphAdmission = graphAdmission; Explanation = explanation; }

    public EveNativeStaticState State => !InstanceAdmission.Succeeded ? EveNativeStaticState.InstanceRejected
        : GraphAdmission!.Succeeded ? EveNativeStaticState.Evaluated : EveNativeStaticState.GraphRejected;
    public EveFitInstanceResult InstanceAdmission { get; }
    public EveNativeGraphAdmissionResult? GraphAdmission { get; }
    public EveNativeQueryExplanation? Explanation { get; }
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
