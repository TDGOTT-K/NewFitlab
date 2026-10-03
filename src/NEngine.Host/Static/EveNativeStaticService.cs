using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static;

public enum EveNativeStaticState { InstanceRejected, GraphRejected, Evaluated }

public sealed class EveNativeStaticResult
{
    internal EveNativeStaticResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryEvaluation? evaluation)
    {
        InstanceAdmission = instanceAdmission;
        GraphAdmission = graphAdmission;
        Evaluation = evaluation;
    }

    public EveNativeStaticState State => !InstanceAdmission.Succeeded ? EveNativeStaticState.InstanceRejected
        : GraphAdmission!.Succeeded ? EveNativeStaticState.Evaluated : EveNativeStaticState.GraphRejected;
    public EveFitInstanceResult InstanceAdmission { get; }
    public EveNativeGraphAdmissionResult? GraphAdmission { get; }
    public EveNativeQueryEvaluation? Evaluation { get; }
}

/// <summary>Read-only cold requests over one admitted data set; each evaluation owns its state.</summary>
public sealed class EveNativeStaticService(AdmittedEveStaticData data)
{
    public AdmittedEveStaticData Data { get; } = data;

    public EveNativeStaticResult Evaluate(ReadOnlyMemory<byte> requestJson,
        IReadOnlyList<EveNativeEffectSelection> orderedSelections, IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var instances = EveFitInstanceAdmission.Compile(requestJson, Data);
        if (!instances.Succeeded) return new(instances, null, null);
        var graph = EveNativeGraphAdmission.Compile(instances.Plan!, Data, orderedSelections, orderedQueries);
        return new(instances, graph, graph.Query?.Evaluate());
    }
}
