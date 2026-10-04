using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static;

public enum EveNativeStaticState
{
    InstanceRejected, GraphRejected, Evaluated, ApplicationRejected, QualificationRejected,
}

public sealed class EveNativeStaticResult
{
    internal EveNativeStaticResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryEvaluation? evaluation)
        : this(instanceAdmission, graphAdmission, evaluation, null) { }

    internal EveNativeStaticResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryEvaluation? evaluation,
        EveOrdinaryEffectResult? application)
        : this(instanceAdmission, graphAdmission, evaluation, application, null, null) { }

    internal EveNativeStaticResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryEvaluation? evaluation,
        EveOrdinaryEffectResult? application, EveOrdinaryQualificationPlanningResult? qualificationPlanning,
        EveOrdinaryQualificationResult? qualification)
    {
        InstanceAdmission = instanceAdmission;
        GraphAdmission = graphAdmission;
        Evaluation = evaluation;
        Application = application;
        QualificationPlanning = qualificationPlanning; Qualification = qualification;
    }

    public EveNativeStaticState State => !InstanceAdmission.Succeeded ? EveNativeStaticState.InstanceRejected
        : Application is { Succeeded: false } ? EveNativeStaticState.ApplicationRejected
        : QualificationPlanning is { Succeeded: false } ? EveNativeStaticState.QualificationRejected
        : !GraphAdmission!.Succeeded ? EveNativeStaticState.GraphRejected
        : Qualification is { PermitsUserReads: false } ? EveNativeStaticState.QualificationRejected
        : EveNativeStaticState.Evaluated;
    public EveFitInstanceResult InstanceAdmission { get; }
    public EveNativeGraphAdmissionResult? GraphAdmission { get; }
    public EveNativeQueryEvaluation? Evaluation { get; }
    public EveOrdinaryEffectResult? Application { get; }
    public EveOrdinaryQualificationPlanningResult? QualificationPlanning { get; }
    public EveOrdinaryQualificationResult? Qualification { get; }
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
